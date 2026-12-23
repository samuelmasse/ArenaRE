namespace ArenaRE;

/// <summary>Shared per-frame billboard projection parameters for Modern 3D sprite emitters.</summary>
public readonly record struct SpriteBuildContext(
    Vec2 CamXZ,
    Vec2 CamRightXZ,
    Vec2 CamFwdXZ,
    Vec2i PlayerTile,
    float EyeUp,
    float SinPitch,
    float CosPitch,
    int CeilH,
    int DrawRings,
    float InterpAlpha,
    uint AnimTick)
{
    /// <summary>Returns whether world coordinate (<paramref name="wx"/>, <paramref name="wz"/>) is in front and in draw range.</summary>
    public bool IsWithinRange(float wx, float wz)
    {
        var dx = wx - CamXZ.X;
        var dz = wz - CamXZ.Y;
        var horizDepth = dx * CamFwdXZ.X + dz * CamFwdXZ.Y;

        if (MathF.Abs(SinPitch) <= 0.0001f)
        {
            if (horizDepth <= LevelRasterConstants.SpriteMinDepth)
                return false;
        }
        else
        {
            var vertSpan = SinPitch >= 0f ? MathF.Max(CeilH, EyeUp + 128f) - EyeUp : MathF.Min(-98f, EyeUp - 128f) - EyeUp;

            if (horizDepth * CosPitch + vertSpan * SinPitch <= LevelRasterConstants.SpriteMinDepth * CosPitch)
                return false;
        }

        var col = (int)MathF.Floor(wx / LevelVoxelGrid.TileUnits);
        var row = (int)MathF.Floor(wz / LevelVoxelGrid.TileUnits);
        return Math.Abs(col - PlayerTile.X) <= DrawRings && Math.Abs(row - PlayerTile.Y) <= DrawRings;
    }
}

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

    /// <summary>Emits all visible actor Ents from <see cref="LevelActorBag"/> into opaque and translucent vertex buffers.</summary>
    public void EmitActors(GpuSpriteVertexBuffer opaqueVerts, GpuSpriteVertexBuffer translucentVerts, in SpriteBuildContext ctx)
    {
        var ents = actorBag.Ents;

        for (var i = 0; i < ents.Length; i++)
        {
            var ent = ents[i];

            if (!ent.IsAlive)
                continue;

            var pos = snapshot.LerpActorPosition(ent, ctx.InterpAlpha);

            if (!ctx.IsWithinRange(pos.X, pos.Y))
                continue;

            var isDead = (ent.Flags & LevelEntFlags.Dead) != 0;
            var isHumanoid = (ent.Flags & LevelEntFlags.Humanoid) != 0;
            var isAttacking = isHumanoid ? ent.AnimFrame >= 6 && ent.AnimFrame != 255 : !isDead && ent.AnimFrame >= 8;
            var creatureId = ent.CreatureTypeId;
            var isTranslucent = creatureId is 12 or 15 || (!isDead && (ent.Flags & LevelEntFlags.Invisible) != 0);
            var relativeOctant = ResolveRelativeOctant(in ctx, ent, pos.X, pos.Y);
            var dst = isTranslucent ? translucentVerts : opaqueVerts;

            if (!isDead && (ent.Kind == LevelEntKind.Townsfolk || creatureId is 100 or 101))
            {
                EmitTownsfolkActor(dst, in ctx, ent, pos, relativeOctant, isTranslucent);
                continue;
            }

            var isStaticCorpse = isDead && (ent.Flags & LevelEntFlags.Humanoid) != 0 && ent.AnimFrame == 255;

            if (!isStaticCorpse
                && (creatureId == 102 || creatureId is >= 24 and <= 41)
                && TryEmitLayeredHumanoid(dst, in ctx, ent, pos, creatureId, relativeOctant, isAttacking, isTranslucent))
            {
                continue;
            }

            EmitStandardCreature(dst, in ctx, ent, pos, creatureId, relativeOctant, isAttacking, isDead, isStaticCorpse, isTranslucent);
        }
    }

    private void EmitStandardCreature(
        GpuSpriteVertexBuffer dst,
        in SpriteBuildContext ctx,
        EntMutIdx ent,
        Vec3 pos,
        int creatureId,
        int relativeOctant,
        bool isAttacking,
        bool isDead,
        bool isStaticCorpse,
        bool isTranslucent)
    {
        if (!textures.ResolveCreatureSprite(creatureId, relativeOctant, isAttacking, isDead, ent.AnimFrame, out var frame, out var flipX))
            return;

        var texId = assets.GetOrUploadRawSprite(frame.Pixels, frame.Size.X, frame.Size.Y);
        var scaleMod = isStaticCorpse ? 0 : LookupMonsterScale(creatureId);
        var worldW = scaleMod > 0 ? (frame.Size.X * scaleMod) / 256f : (float)frame.Size.X;
        var worldH = scaleMod > 0 ? (frame.Size.Y * scaleMod) / 256f : (float)frame.Size.Y;

        if (!isStaticCorpse)
            worldH = (worldH * LevelRasterConstants.DefaultActorHeightScale) / 256f;
        else flipX = false;

        var botUp = -pos.Z;
        var flags = 0u;

        if (isTranslucent)
        {
            var renderCarry = session.State.Carryover.Render;
            flags = GpuSpriteVertex.FlagTranslucent
                | ((uint)renderCarry.ActiveLightTableRemapPrimary << 8)
                | ((uint)renderCarry.ActiveLightTableRemapSecondary << 16);
        }

        dst.AddBillboard(
            (pos.X, pos.Y),
            botUp,
            botUp + worldH,
            worldW * 0.5f,
            0f,
            0f,
            ctx.CamRightXZ,
            ctx.CamFwdXZ,
            frame.Size.X,
            frame.Size.Y,
            flipX,
            texId,
            flags);
    }

    private void EmitTownsfolkActor(
        GpuSpriteVertexBuffer dst,
        in SpriteBuildContext ctx,
        EntMutIdx ent,
        Vec3 pos,
        int relativeOctant,
        bool isTranslucent)
    {
        var isFemale = ent.CreatureTypeId == 101;

        if (!textures.GetTownsfolkSprite(isFemale, relativeOctant, ent.AnimFrame, out var frame, out var flipX))
            return;

        var colorMask = LevelRenderMath.ComputeTownsfolkColorMask(ent);
        var province = session.Geography.Location.ProvinceIndex;
        textures.BuildPersonPaletteRemap([], colorMask, province, townsfolkRemap);

        var texId = assets.GetOrUploadRawSprite(frame.Pixels, frame.Size.X, frame.Size.Y);
        var lutTexId = assets.GetOrUploadRemapLut(colorMask, province, townsfolkRemap);
        var worldW = (float)frame.Size.X;
        var worldH = (frame.Size.Y * Math.Max(1, config.Options.SpriteHeightScale)) / 256f;
        var flags = isTranslucent
            ? GpuSpriteVertex.FlagTranslucent
            : (lutTexId != LevelVulkanAssets.FallbackTexId
                ? GpuSpriteVertex.FlagRemapLut | ((lutTexId & 0x1FFFu) << 16)
                : 0u);
        dst.AddBillboard(
            (pos.X, pos.Y),
            pos.Z,
            pos.Z + worldH,
            worldW * 0.5f,
            0f,
            0f,
            ctx.CamRightXZ,
            ctx.CamFwdXZ,
            frame.Size.X,
            frame.Size.Y,
            flipX,
            texId,
            flags);
    }

    private bool TryEmitLayeredHumanoid(
        GpuSpriteVertexBuffer dst,
        in SpriteBuildContext ctx,
        EntMutIdx ent,
        Vec3 pos,
        int creatureId,
        int relativeOctant,
        bool isAttacking,
        bool isTranslucent)
    {
        var plan = ResolveHumanoidPlan(ent, creatureId, out var includeWeapon);
        var layers = config.SpriteCache.OutfitLayersScratch;

        if (!textures.ResolveOutfitLayers(plan, relativeOctant, isAttacking, ent.AnimFrame, layers, false, includeWeapon))
            return false;

        var flags = isTranslucent ? GpuSpriteVertex.FlagTranslucent : 0u;
        var heightScale = Math.Max(1, config.Options.SpriteHeightScale);

        for (var i = 0; i < layers.Count; i++)
        {
            var layer = layers[i];
            var frame = layer.Frame;
            var texId = assets.GetOrUploadRawSprite(frame.Pixels, frame.Size.X, frame.Size.Y);
            var worldW = (float)frame.Size.X;
            var worldH = (frame.Size.Y * heightScale) / 256f;
            var botUp = pos.Z - layer.HeightOffset;
            dst.AddBillboard(
                (pos.X, pos.Y),
                botUp,
                botUp + worldH,
                worldW * 0.5f,
                layer.LateralShift,
                i * LayerDepthStep,
                ctx.CamRightXZ,
                ctx.CamFwdXZ,
                frame.Size.X,
                frame.Size.Y,
                layer.FlipX,
                texId,
                flags);
        }

        return layers.Count > 0;
    }

    private LevelOutfitSpritePlan ResolveHumanoidPlan(EntMutIdx ent, int creatureId, out bool includeWeapon)
    {
        includeWeapon = true;

        if (creatureId == 102)
        {
            var rank = Math.Clamp(ent.AiState, 0, 2);
            config.SpriteCache.GuardPlans[rank] ??= textures.BuildGuardOutfitPlan(rank, false);
            return config.SpriteCache.GuardPlans[rank]!.Value;
        }

        var classPlans = config.SpriteCache.NpcClassPlans;
        var classIdx = Math.Clamp(creatureId - 24, 0, classPlans.Length - 1);
        var resolver = config.Options.ResolveHumanoidOutfit;

        if (resolver != null)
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

    private static int ResolveRelativeOctant(in SpriteBuildContext ctx, EntMutIdx ent, float wx, float wz)
    {
        if ((ent.Flags & LevelEntFlags.Dead) != 0
            || (ent.Kind == LevelEntKind.Townsfolk && (ent.Flags & LevelEntFlags.Busy) != 0))
            return LevelTextureBank.EncodeDosActorView(0, (ent.Flags & LevelEntFlags.Mirror) != 0);

        var headingToPlayer = LevelSkyMath.ComputeHeading((ushort)wx, (ushort)wz, (ushort)ctx.CamXZ.X, (ushort)ctx.CamXZ.Y);
        var viewIdx = LevelTextureBank.ComputeDosActorView(ent.Heading, headingToPlayer, out var flipX);
        return LevelTextureBank.EncodeDosActorView(viewIdx, flipX);
    }
}
