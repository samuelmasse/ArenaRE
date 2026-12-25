namespace ArenaRE;

/// <summary>Emits 3D billboards for directional creatures, palette-remapped townsfolk, and layered humanoids/guards.</summary>
[Level]
public class LevelVulkanActorSpriteEmitter(
    AppArenaContent content,
    WorldSession session,
    LevelTextureBank textures,
    LevelRenderConfigState config,
    LevelActorBag actorBag,
    LevelVulkanAssets assets,
    LevelRenderSnapshot snapshot)
{
    private const float LayerDepthStep = 0.2f;

    private readonly byte[] townsfolkRemap = new byte[256];

    /// <summary>Emits all visible actor Ents from <see cref="LevelActorBag"/> or the pre-tick snapshot into vertex buffers.</summary>
    public void EmitActors(
        GpuSpriteVertexBuffer opaqueVerts,
        GpuSpriteVertexBuffer translucentVerts,
        LevelVoxelGrid grid,
        ReadOnlySpan<ushort> wallPlane,
        in SpriteBuildContext ctx,
        Dictionary<int, float> cellOverlayMinZ)
    {
        if (snapshot.HasPreTickSnapshot && ctx.InterpAlpha < 0.999f)
        {
            var prevs = snapshot.PreTickActors;

            for (var i = 0; i < prevs.Count; i++)
            {
                var prev = prevs[i];
                var pos = snapshot.InterpolateActorPosition(in prev, ctx.InterpAlpha);
                var sameCellPull = ctx.UseClassicProjection
                    ? LevelVulkanSpriteDepthHelper.ComputeSameCellSlotPull(snapshot, prevs, i, pos, in ctx)
                    : 0f;
                var cornerPull = ctx.UseClassicProjection && ctx.AllowClassicHorizontalCull
                    ? LevelVulkanSpriteDepthHelper.ComputeCardinalFlatCornerPull(
                        grid, wallPlane, in ctx, (int)pos.X >> 7, (int)pos.Y >> 7, (int)pos.X, (int)pos.Y)
                    : 0f;
                EmitSingleActor(
                    opaqueVerts, translucentVerts, in ctx, prev.Ent, pos,
                    prev.Heading, prev.CreatureTypeId, prev.AnimFrame, prev.Flags, prev.Kind, prev.ColorMaskOrRank,
                    MathF.Max(sameCellPull, cornerPull), cellOverlayMinZ);
            }

            return;
        }

        var ents = actorBag.Ents;

        for (var i = 0; i < ents.Length; i++)
        {
            var ent = ents[i];

            if (!ent.IsAlive)
                continue;

            var colorOrRank = ent.Kind == LevelEntKind.Townsfolk || ent.CreatureTypeId is 100 or 101
                ? LevelRenderMath.ComputeTownsfolkColorMask(ent)
                : (ushort)Math.Clamp(ent.AiState, 0, 255);
            EmitSingleActor(
                opaqueVerts, translucentVerts, in ctx, ent, new(ent.Position.X, ent.Position.Y, ent.Position.Z),
                ent.Heading, ent.CreatureTypeId, ent.AnimFrame, ent.Flags, ent.Kind, colorOrRank, 0f, cellOverlayMinZ);
        }
    }

    private void EmitSingleActor(
        GpuSpriteVertexBuffer opaqueVerts,
        GpuSpriteVertexBuffer translucentVerts,
        in SpriteBuildContext ctx,
        EntMutIdx ent,
        Vec3 pos,
        int heading,
        int creatureId,
        int animFrame,
        LevelEntFlags entFlags,
        LevelEntKind kind,
        ushort colorOrRank,
        float sameCellPull,
        Dictionary<int, float> cellOverlayMinZ)
    {
        if (ctx.UseClassicProjection)
        {
            if (!ctx.IsWithinDrawRings(pos.X, pos.Y))
                return;
        }
        else if (!ctx.IsWithinRange(pos.X, pos.Y))
        {
            return;
        }

        var isDead = (entFlags & LevelEntFlags.Dead) != 0;
        var isHumanoid = (entFlags & LevelEntFlags.Humanoid) != 0;
        var isAttacking = isHumanoid ? animFrame >= 6 && animFrame != 255 : !isDead && animFrame >= 8;
        var isTranslucent = creatureId is 12 or 15 || (!isDead && (entFlags & LevelEntFlags.Invisible) != 0);
        var relativeOctant = ResolveRelativeOctant(in ctx, heading, entFlags, kind, pos.X, pos.Y);
        var dst = isTranslucent ? translucentVerts : opaqueVerts;

        if (!isDead && (kind == LevelEntKind.Townsfolk || creatureId is 100 or 101))
        {
            EmitTownsfolkActor(
                dst, in ctx, pos, creatureId, animFrame, colorOrRank, relativeOctant, isTranslucent,
                sameCellPull, cellOverlayMinZ);
            return;
        }

        var isStaticCorpse = isDead && isHumanoid && animFrame == 255;

        if (!isStaticCorpse
            && (creatureId == 102 || creatureId is >= 24 and <= 41)
            && TryEmitLayeredHumanoid(
                dst, in ctx, ent, pos, creatureId, animFrame, colorOrRank, relativeOctant, isAttacking,
                isTranslucent, sameCellPull, cellOverlayMinZ))
        {
            return;
        }

        EmitStandardCreature(
            dst, in ctx, pos, creatureId, animFrame, relativeOctant, isAttacking, isDead, isStaticCorpse,
            isTranslucent, sameCellPull, cellOverlayMinZ);
    }

    private void EmitStandardCreature(
        GpuSpriteVertexBuffer dst, in SpriteBuildContext ctx, Vec3 pos, int creatureId, int animFrame,
        int relativeOctant, bool isAttacking, bool isDead, bool isStaticCorpse, bool isTranslucent,
        float sameCellPull, Dictionary<int, float> cellOverlayMinZ)
    {
        if (!textures.ResolveCreatureSprite(creatureId, relativeOctant, isAttacking, isDead, animFrame, out var frame, out var flipX))
            return;

        var texId = assets.GetOrUploadRawSprite(frame.Pixels, frame.Size.X, frame.Size.Y);
        var scaleMod = isStaticCorpse ? 0 : LookupMonsterScale(creatureId);
        var flags = BuildTranslucentFlags(isTranslucent);

        if (ctx.UseClassicProjection)
        {
            var relBaseY = (int)pos.Z + (int)ctx.EyeUp;

            if (isStaticCorpse)
            {
                LevelVulkanClassicSpriteProjection.TryEmitFlat(
                    dst, snapshot, in ctx, (int)pos.X, (int)pos.Y, relBaseY,
                    frame.Size.X, frame.Size.Y, false, false, false, false, true,
                    LevelRasterConstants.ViewportHeight - 1, 0f, texId, flags);
            }
            else if (LevelVulkanClassicSpriteProjection.TryEmitFramed(
                dst, snapshot, in ctx, (int)pos.X, (int)pos.Y, 0, relBaseY,
                frame.Size.X, frame.Size.Y, false, scaleMod, true, LevelRasterConstants.DefaultActorHeightScale,
                flipX, sameCellPull, false, new(int.MinValue, int.MaxValue), float.PositiveInfinity,
                texId, flags, out var emittedZ) && !isTranslucent)
            {
                RecordCellMinZ(cellOverlayMinZ, (int)pos.X, (int)pos.Y, emittedZ);
            }

            return;
        }

        var worldW = scaleMod > 0 ? (frame.Size.X * scaleMod) / 256f : (float)frame.Size.X;
        var worldH = scaleMod > 0 ? (frame.Size.Y * scaleMod) / 256f : (float)frame.Size.Y;

        if (!isStaticCorpse)
            worldH = (worldH * LevelRasterConstants.DefaultActorHeightScale) / 256f;
        else flipX = false;

        var botUp = -pos.Z;
        dst.AddBillboard(
            (pos.X, pos.Y), botUp, botUp + worldH, worldW * 0.5f, 0f, 0f,
            ctx.CamRightXZ, ctx.CamFwdXZ, frame.Size.X, frame.Size.Y, flipX, texId, flags);
    }

    private void EmitTownsfolkActor(
        GpuSpriteVertexBuffer dst,
        in SpriteBuildContext ctx,
        Vec3 pos,
        int creatureId,
        int animFrame,
        ushort colorMask,
        int relativeOctant,
        bool isTranslucent,
        float sameCellPull,
        Dictionary<int, float> cellOverlayMinZ)
    {
        if (!textures.GetTownsfolkSprite(creatureId == 101, relativeOctant, animFrame, out var frame, out var flipX))
            return;

        var province = session.Geography.Location.ProvinceIndex;
        textures.BuildPersonPaletteRemap([], colorMask, province, townsfolkRemap);

        var texId = assets.GetOrUploadRawSprite(frame.Pixels, frame.Size.X, frame.Size.Y);
        var lutTexId = assets.GetOrUploadRemapLut(colorMask, province, townsfolkRemap);
        var flags = isTranslucent
            ? GpuSpriteVertex.FlagTranslucent
            : (lutTexId != LevelVulkanAssets.FallbackTexId
                ? GpuSpriteVertex.FlagRemapLut | ((lutTexId & 0x1FFFu) << 16)
                : 0u);

        if (ctx.UseClassicProjection)
        {
            if (LevelVulkanClassicSpriteProjection.TryEmitFramed(
                dst, snapshot, in ctx, (int)pos.X, (int)pos.Y, 0, -(int)pos.Z + (int)ctx.EyeUp,
                frame.Size.X, frame.Size.Y, false, 0, true, config.Options.SpriteHeightScale,
                flipX, sameCellPull, false, new(int.MinValue, int.MaxValue), float.PositiveInfinity,
                texId, flags, out var emittedZ) && !isTranslucent)
            {
                RecordCellMinZ(cellOverlayMinZ, (int)pos.X, (int)pos.Y, emittedZ);
            }

            return;
        }

        var worldH = (frame.Size.Y * Math.Max(1, config.Options.SpriteHeightScale)) / 256f;
        dst.AddBillboard(
            (pos.X, pos.Y), pos.Z, pos.Z + worldH, frame.Size.X * 0.5f, 0f, 0f,
            ctx.CamRightXZ, ctx.CamFwdXZ, frame.Size.X, frame.Size.Y, flipX, texId, flags);
    }

    private bool TryEmitLayeredHumanoid(
        GpuSpriteVertexBuffer dst,
        in SpriteBuildContext ctx,
        EntMutIdx ent,
        Vec3 pos,
        int creatureId,
        int animFrame,
        ushort guardRankRaw,
        int relativeOctant,
        bool isAttacking,
        bool isTranslucent,
        float sameCellPull,
        Dictionary<int, float> cellOverlayMinZ)
    {
        var plan = ResolveHumanoidPlan(ent, creatureId, guardRankRaw, out var includeWeapon);
        var layers = config.SpriteCache.OutfitLayersScratch;

        if (!textures.ResolveOutfitLayers(plan, relativeOctant, isAttacking, animFrame, layers, false, includeWeapon))
            return false;

        var flags = isTranslucent ? GpuSpriteVertex.FlagTranslucent : 0u;
        var heightScale = Math.Max(1, config.Options.SpriteHeightScale);
        var baseRelY = -(int)pos.Z + (int)ctx.EyeUp;
        var minLayerZ = float.PositiveInfinity;

        for (var i = 0; i < layers.Count; i++)
        {
            var layer = layers[i];
            var frame = layer.Frame;
            var texId = assets.GetOrUploadRawSprite(frame.Pixels, frame.Size.X, frame.Size.Y);

            if (ctx.UseClassicProjection)
            {
                if (LevelVulkanClassicSpriteProjection.TryEmitFramed(
                    dst, snapshot, in ctx, (int)pos.X, (int)pos.Y, layer.LateralShift, baseRelY + layer.HeightOffset,
                    frame.Size.X, frame.Size.Y, false, 0, true, config.Options.SpriteHeightScale,
                    layer.FlipX, sameCellPull + i * LayerDepthStep, false, new(int.MinValue, int.MaxValue),
                    float.PositiveInfinity, texId, flags, out var emittedZ))
                {
                    minLayerZ = MathF.Min(minLayerZ, emittedZ);
                }

                continue;
            }

            var worldH = (frame.Size.Y * heightScale) / 256f;
            var botUp = pos.Z - layer.HeightOffset;
            dst.AddBillboard(
                (pos.X, pos.Y), botUp, botUp + worldH, frame.Size.X * 0.5f, layer.LateralShift, i * LayerDepthStep,
                ctx.CamRightXZ, ctx.CamFwdXZ, frame.Size.X, frame.Size.Y, layer.FlipX, texId, flags);
        }

        if (ctx.UseClassicProjection && !isTranslucent && !float.IsPositiveInfinity(minLayerZ))
            RecordCellMinZ(cellOverlayMinZ, (int)pos.X, (int)pos.Y, minLayerZ);

        return layers.Count > 0;
    }

    private static void RecordCellMinZ(Dictionary<int, float> cellOverlayMinZ, int wx, int wz, float emittedZ)
    {
        var cellIdx = ((wz >> 7) << 7) | (wx >> 7);
        cellOverlayMinZ[cellIdx] = cellOverlayMinZ.TryGetValue(cellIdx, out var prevZ)
            ? MathF.Min(prevZ, emittedZ)
            : emittedZ;
    }

    private uint BuildTranslucentFlags(bool isTranslucent)
    {
        if (!isTranslucent)
            return 0u;

        var renderCarry = session.State.Carryover.Render;
        return GpuSpriteVertex.FlagTranslucent
            | ((uint)renderCarry.ActiveLightTableRemapPrimary << 8)
            | ((uint)renderCarry.ActiveLightTableRemapSecondary << 16);
    }

    private LevelOutfitSpritePlan ResolveHumanoidPlan(EntMutIdx ent, int creatureId, ushort guardRankRaw, out bool includeWeapon)
    {
        includeWeapon = true;

        if (creatureId == 102)
        {
            var rank = Math.Clamp((int)guardRankRaw, 0, 2);
            config.SpriteCache.GuardPlans[rank] ??= textures.BuildGuardOutfitPlan(rank, false);
            return config.SpriteCache.GuardPlans[rank]!.Value;
        }

        var classPlans = config.SpriteCache.NpcClassPlans;
        var classIdx = Math.Clamp(creatureId - 24, 0, classPlans.Length - 1);
        var resolver = config.Options.ResolveHumanoidOutfit;

        if (resolver != null && ent.IsAlive)
        {
            var info = resolver(ent);

            if (info.Found)
            {
                includeWeapon = info.HasDrawnWeaponLayer;
                var effIdx = Math.Clamp(info.ClassIdx, 0, classPlans.Length - 1);
                var key = (uint)effIdx
                    | ((uint)info.WeaponType << 8)
                    | ((uint)info.ArmorQuality << 16)
                    | ((uint)info.ShieldType << 20)
                    | (info.IsFemale ? 0x80000000u : 0u);
                var cache = config.SpriteCache.DynamicHumanoidPlans;

                if (!cache.TryGetValue(key, out var plan))
                {
                    plan = textures.BuildHumanoidOutfitPlan(effIdx, info.IsFemale, info.WeaponType, info.ArmorQuality, info.ShieldType);
                    cache[key] = plan;
                }

                return plan;
            }
        }

        classPlans[classIdx] ??= textures.BuildNpcClassOutfitPlan(classIdx, false);
        return classPlans[classIdx]!.Value;
    }

    private int LookupMonsterScale(int creatureTypeId)
    {
        if (creatureTypeId is (< 1 or > 23) and not 42)
            return 0;

        var idx = creatureTypeId == 42 ? 23 : creatureTypeId - 1;
        return content.Catalog.Tables.Combat.MonsterScaleTable[idx];
    }

    private static int ResolveRelativeOctant(
        in SpriteBuildContext ctx, int heading, LevelEntFlags flags, LevelEntKind kind, float wx, float wz)
    {
        if ((flags & LevelEntFlags.Dead) != 0
            || (kind == LevelEntKind.Townsfolk && (flags & LevelEntFlags.Busy) != 0))
            return LevelTextureBank.EncodeDosActorView(0, (flags & LevelEntFlags.Mirror) != 0);

        var headingToPlayer = LevelSkyMath.ComputeHeading((ushort)wx, (ushort)wz, (ushort)ctx.CamXZ.X, (ushort)ctx.CamXZ.Y);
        var viewIdx = LevelTextureBank.ComputeDosActorView(heading, headingToPlayer, out var flipX);
        return LevelTextureBank.EncodeDosActorView(viewIdx, flipX);
    }
}
