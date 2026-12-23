namespace ArenaRE;

/// <summary>Renders 8-directional creatures, palette-remapped townsfolk, and multi-layer humanoid NPCs and city guards.</summary>
[Level]
public class LevelRenderActorSprites(
    AppArenaContent content,
    WorldSession session,
    LevelTextureBank textures,
    LevelClassicLightEngine lightEngine,
    LevelClassicRasterizer rasterizer,
    LevelRenderState state,
    LevelRenderConfigState config,
    LevelRenderPicker picker)
{
    /// <summary>Returns frame-0 stale carryover actors when active, or an empty list otherwise.</summary>
    public IReadOnlyList<StaleColumnListActor> GetFrameZeroStaleActors() =>
        config.Options.DosFrameCounter == 0 ? session.State.Carryover.StaleColumnListActors : [];

    /// <summary>Projects, shades, and draws one frame-0 stale carryover townsfolk sprite.</summary>
    public void DrawStaleCarryoverActor(ClassicFramebuffer framebuffer, int index)
    {
        var list = session.State.Carryover.StaleColumnListActors;

        if ((uint)index >= (uint)list.Count)
            return;

        var stale = list[index];

        if (stale.CreatureTypeId is not (100 or 101))
            return;

        var worldX = stale.Position.X;
        var worldZ = stale.Position.Y;
        var (rotX, rotZ) = rasterizer.RotateXZ(
            state.Frame.Pose.Heading, (short)(worldX - state.Frame.Pose.CamX), (short)(worldZ - state.Frame.Pose.CamZ));

        if (rotZ <= LevelRasterConstants.SpriteMinDepth)
            return;

        var shadeRow = state.Frame.Light.IsFullDaylight ? 0 : lightEngine.EvaluateLightAt(worldX, worldZ, -1, false);

        if (!state.Frame.Light.IsFullDaylight && state.Frame.Light.LightRowLimit > 0
            && shadeRow >= state.Frame.Light.LightRowLimit)
            return;

        var staleViewIdx = LevelActorViewMath.ComputeActorViewOctant(stale.EncodedView, out _);

        if (textures.IsStaleTownsfolkSlotClobberedByCreature(stale.CreatureTypeId == 101, staleViewIdx))
            return;

        if (!textures.GetTownsfolkSprite(
                stale.CreatureTypeId == 101, stale.EncodedView, stale.AnimFrame, out var rawFrame, out var flipX))
        {
            return;
        }

        var relBaseY = -stale.Position.Z + state.Frame.Pose.EyeHeight;
        var projIn = new SpriteProjectionInput(rotX, rotZ, relBaseY, rawFrame.Size.X, rawFrame.Size.Y);

        if (!LevelSpriteProjectionMath.ComputeFramedSpriteProjection(
                in projIn, in state.Frame.Pose.Camera, false, 0, true, config.Options.SpriteHeightScale, out var projRect))
        {
            return;
        }

        BlitRemappedTownsfolk(framebuffer, rawFrame, in projRect, stale.ColorMask, shadeRow, flipX, false);
    }

    /// <summary>Projects, shades, and draws one actor Ent and records its screen-space pick region.</summary>
    public void DrawActorEnt(ClassicFramebuffer framebuffer, int bagIndex, EntMutIdx ent)
    {
        var worldX = ent.Position.X;
        var worldZ = ent.Position.Y;
        var (rotX, rotZ) = rasterizer.RotateXZ(
            state.Frame.Pose.Heading, (short)(worldX - state.Frame.Pose.CamX), (short)(worldZ - state.Frame.Pose.CamZ));

        if (rotZ <= LevelRasterConstants.SpriteMinDepth)
            return;

        var relativeOctant = ResolveRelativeOctant(ent, worldX, worldZ);
        var isDead = (ent.Flags & LevelEntFlags.Dead) != 0;
        var isHumanoid = (ent.Flags & LevelEntFlags.Humanoid) != 0;
        var isVisuallyDead = isDead && (!isHumanoid || ent.AnimFrame == 255);

        if (config.SuppressLiveCreatures && !isVisuallyDead && ent.Kind == LevelEntKind.Creature)
            return;

        var isAttacking = isHumanoid
            ? ent.AnimFrame >= 6 && ent.AnimFrame != 255
            : !isDead && ent.AnimFrame >= 8 && ent.AnimFrame != 255;
        var creatureId = ent.CreatureTypeId;
        var shadeRow = state.Frame.Light.IsFullDaylight ? 0 : lightEngine.EvaluateLightAt(worldX, worldZ, -1, false);

        if (!state.Frame.Light.IsFullDaylight && state.Frame.Light.LightRowLimit > 0
            && shadeRow >= state.Frame.Light.LightRowLimit)
            return;

        var isTranslucent = creatureId is 12 or 15 || (!isVisuallyDead && (ent.Flags & LevelEntFlags.Invisible) != 0);

        if (!isDead && (ent.Kind == LevelEntKind.Townsfolk || creatureId is 100 or 101))
        {
            DrawTownsfolkSprite(framebuffer, bagIndex, ent, rotX, rotZ, relativeOctant, shadeRow, isTranslucent);
            return;
        }

        var isStaticHumanoidCorpse = isDead && (ent.Flags & LevelEntFlags.Humanoid) != 0 && ent.AnimFrame == 255;

        if (!isStaticHumanoidCorpse
            && (creatureId == 102 || creatureId is >= 24 and <= 41)
            && DrawLayeredHumanoidActor(
                framebuffer, bagIndex, ent, creatureId, rotX, rotZ, relativeOctant, isAttacking, shadeRow, isTranslucent))
            return;

        DrawStandardCreatureSprite(
            framebuffer,
            bagIndex,
            ent,
            creatureId,
            worldX,
            worldZ,
            rotX,
            rotZ,
            relativeOctant,
            isAttacking,
            isDead,
            isStaticHumanoidCorpse,
            shadeRow,
            isTranslucent);
    }

    private int ResolveRelativeOctant(EntMutIdx ent, int worldX, int worldZ)
    {
        if (((ent.Flags & LevelEntFlags.Dead) != 0
                && ((ent.Flags & LevelEntFlags.Humanoid) == 0 || ent.AnimFrame == 255))
            || (ent.Kind == LevelEntKind.Townsfolk && (ent.Flags & LevelEntFlags.Busy) != 0))
            return LevelTextureBank.EncodeDosActorView(0, (ent.Flags & LevelEntFlags.Mirror) != 0);

        var headingToPlayer = LevelSkyMath.ComputeHeading(
            (ushort)worldX, (ushort)worldZ, (ushort)state.Frame.Pose.CamX, (ushort)state.Frame.Pose.CamZ);
        var dosViewIdx = LevelTextureBank.ComputeDosActorView(ent.Heading, headingToPlayer, out var dosFlipX);
        return LevelTextureBank.EncodeDosActorView(dosViewIdx, dosFlipX);
    }

    private void DrawStandardCreatureSprite(
        ClassicFramebuffer framebuffer,
        int bagIndex,
        EntMutIdx ent,
        int creatureId,
        int worldX,
        int worldZ,
        short rotX,
        short rotZ,
        int relativeOctant,
        bool isAttacking,
        bool isDead,
        bool isStaticHumanoidCorpse,
        int shadeRow,
        bool isTranslucent)
    {
        if (!textures.ResolveCreatureSprite(
                creatureId, relativeOctant, isAttacking, isDead, ent.AnimFrame, out var spriteFrame, out var flipX))
            return;

        var relBaseY = ent.Position.Z + state.Frame.Pose.EyeHeight;
        var projIn = new SpriteProjectionInput(rotX, rotZ, relBaseY, spriteFrame.Size.X, spriteFrame.Size.Y);
        ProjectedSpriteRect projRect;

        if (isStaticHumanoidCorpse)
        {
            flipX = false;

            if (!LevelSpriteProjectionMath.ComputeFlatProjection(
                    in projIn, in state.Frame.Pose.Camera, false, false, 0, false, out projRect))
                return;
        }
        else if (!LevelSpriteProjectionMath.ComputeFramedSpriteProjection(
                     in projIn,
                     in state.Frame.Pose.Camera,
                     false,
                     LookupMonsterSpriteScale(creatureId),
                     true,
                     LevelRasterConstants.DefaultActorHeightScale,
                     out projRect))
        {
            return;
        }

        var renderCarry = session.State.Carryover.Render;

        if (session.Geography.Location.AreaKind != ArenaAreaKind.City
            && spriteFrame.PackedScratchTierSlice is { Length: > 0 } tierSlice)
        {
            renderCarry.CaptureScratchTierWindow(tierSlice, 0);
        }

        var remapPrimary = isTranslucent ? renderCarry.ActiveLightTableRemapPrimary : (byte)0;
        var remapSecondary = isTranslucent ? renderCarry.ActiveLightTableRemapSecondary : (byte)0;
        var row15Odd = isTranslucent ? renderCarry.ActiveLightTableRow15OddByte : (byte)0;
        var blit = new SpriteBlitParams(
            new(projRect.ScreenX, projRect.ScreenY, projRect.DstWidth, projRect.DstHeight, spriteFrame.Size.X, spriteFrame.Size.Y),
            new(flipX, state.Frame.Light.IsFullDaylight, isTranslucent, false, spriteFrame.IsPackedBpp),
            new(shadeRow, state.Frame.World.LightTable, remapPrimary, remapSecondary, row15Odd));
        rasterizer.DrawScaledSprite(framebuffer, spriteFrame.Pixels, in blit);
        picker.RecordSpritePickHit(
            Classic3DPickKind.Actor, bagIndex, new(worldX >> 7, worldZ >> 7), -1, ent.Position, rotZ, in projRect);
    }

    private void DrawTownsfolkSprite(
        ClassicFramebuffer framebuffer,
        int bagIndex,
        EntMutIdx ent,
        short rotX,
        short rotZ,
        int relativeOctant,
        int shadeRow,
        bool isTranslucent)
    {
        var isFemale = ent.CreatureTypeId == 101;

        if (!textures.GetTownsfolkSprite(isFemale, relativeOctant, ent.AnimFrame, out var rawFrame, out var flipX))
            return;

        var relBaseY = -ent.Position.Z + state.Frame.Pose.EyeHeight;
        var projIn = new SpriteProjectionInput(rotX, rotZ, relBaseY, rawFrame.Size.X, rawFrame.Size.Y);

        if (!LevelSpriteProjectionMath.ComputeFramedSpriteProjection(
                in projIn, in state.Frame.Pose.Camera, false, 0, true, config.Options.SpriteHeightScale, out var projRect))
            return;

        var colorMask = LevelRenderMath.ComputeTownsfolkColorMask(ent);
        BlitRemappedTownsfolk(framebuffer, rawFrame, in projRect, colorMask, shadeRow, flipX, isTranslucent);
        picker.RecordSpritePickHit(
            Classic3DPickKind.Actor, bagIndex, new(ent.Position.X >> 7, ent.Position.Y >> 7), -1, ent.Position, rotZ, in projRect);
    }

    private void BlitRemappedTownsfolk(
        ClassicFramebuffer framebuffer,
        LevelSpriteFrame rawFrame,
        in ProjectedSpriteRect projRect,
        ushort colorMask,
        int shadeRow,
        bool flipX,
        bool isTranslucent)
    {
        var lightTable = state.Frame.World.LightTable;
        var baseShadeSpan = !state.Frame.Light.IsFullDaylight && lightTable != null && (uint)shadeRow < (uint)lightTable.RowCount
            ? lightTable.Entries.Slice(shadeRow * LightTable.Columns, LightTable.Columns)
            : [];
        var remap = config.SpriteCache.PersonRemapScratch;
        textures.BuildPersonPaletteRemap(baseShadeSpan, colorMask, session.Geography.Location.ProvinceIndex, remap);
        var srcPixels = rawFrame.Pixels;
        var pixelCount = srcPixels.Length;

        if (config.SpriteCache.RemappedSpriteScratch.Length < pixelCount)
            config.SpriteCache.RemappedSpriteScratch = new byte[pixelCount];

        var dstScratch = config.SpriteCache.RemappedSpriteScratch;

        for (var i = 0; i < pixelCount; i++)
        {
            var px = srcPixels[i];
            dstScratch[i] = px == 0 ? (byte)0 : remap[px];
        }

        var blit = new SpriteBlitParams(
            new(projRect.ScreenX, projRect.ScreenY, projRect.DstWidth, projRect.DstHeight, rawFrame.Size.X, rawFrame.Size.Y),
            new(flipX, true, isTranslucent, false, rawFrame.IsPackedBpp),
            new(0, state.Frame.World.LightTable, 0, 0, 0));
        rasterizer.DrawScaledSprite(framebuffer, dstScratch.AsSpan(0, pixelCount), in blit);
    }

    private bool DrawLayeredHumanoidActor(
        ClassicFramebuffer framebuffer,
        int bagIndex,
        EntMutIdx ent,
        int creatureId,
        short rotX,
        short rotZ,
        int relativeOctant,
        bool isAttacking,
        int shadeRow,
        bool isTranslucent)
    {
        var plan = ResolveHumanoidOutfitPlan(ent, creatureId, out var includeWeaponLayer);
        var layers = config.SpriteCache.OutfitLayersScratch;

        if (!textures.ResolveOutfitLayers(plan, relativeOctant, isAttacking, ent.AnimFrame, layers, false, includeWeaponLayer))
            return false;

        var baseRelY = -ent.Position.Z + state.Frame.Pose.EyeHeight;

        for (var i = 0; i < layers.Count; i++)
        {
            var layer = layers[i];
            var layerFrame = layer.Frame;
            var projIn = new SpriteProjectionInput(
                rotX + layer.LateralShift, rotZ, baseRelY + layer.HeightOffset, layerFrame.Size.X, layerFrame.Size.Y);

            if (!LevelSpriteProjectionMath.ComputeFramedSpriteProjection(
                    in projIn, in state.Frame.Pose.Camera, false, 0, true, config.Options.SpriteHeightScale, out var projRect))
                continue;

            if (session.Geography.Location.AreaKind != ArenaAreaKind.City
                && layerFrame.PackedScratchTierSlice is { Length: > 0 } layerSlice)
            {
                session.State.Carryover.Render.CaptureScratchTierWindow(layerSlice, 0);
            }

            var blit = new SpriteBlitParams(
                new(projRect.ScreenX, projRect.ScreenY, projRect.DstWidth, projRect.DstHeight, layerFrame.Size.X, layerFrame.Size.Y),
                new(layer.FlipX, state.Frame.Light.IsFullDaylight, isTranslucent, false, layerFrame.IsPackedBpp),
                new(shadeRow, state.Frame.World.LightTable, 0, 0, 0));
            rasterizer.DrawScaledSprite(framebuffer, layerFrame.Pixels, in blit);

            if (i == 0)
            {
                picker.RecordSpritePickHit(
                    Classic3DPickKind.Actor, bagIndex, new(ent.Position.X >> 7, ent.Position.Y >> 7), -1, ent.Position, rotZ, in projRect);
            }
        }

        return layers.Count > 0;
    }

    private LevelOutfitSpritePlan ResolveHumanoidOutfitPlan(EntMutIdx ent, int creatureId, out bool includeWeaponLayer)
    {
        includeWeaponLayer = true;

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
                includeWeaponLayer = info.HasDrawnWeaponLayer;
                var effectiveClassIdx = Math.Clamp(info.ClassIdx, 0, classPlans.Length - 1);
                var key = (uint)effectiveClassIdx
                    | ((uint)info.WeaponType << 8)
                    | ((uint)info.ArmorQuality << 16)
                    | ((uint)info.ShieldType << 20)
                    | (info.IsFemale ? 0x80000000u : 0u);
                var cache = config.SpriteCache.DynamicHumanoidPlans;

                if (!cache.TryGetValue(key, out var plan))
                {
                    plan = textures.BuildHumanoidOutfitPlan(
                        effectiveClassIdx, info.IsFemale, info.WeaponType, info.ArmorQuality, info.ShieldType);
                    cache[key] = plan;
                }

                return plan;
            }
        }

        classPlans[classIdx] ??= textures.BuildNpcClassOutfitPlan(classIdx, false);
        return classPlans[classIdx]!.Value;
    }

    private int LookupMonsterSpriteScale(int creatureTypeId)
    {
        if (creatureTypeId is (< 1 or > 23) and not 42)
            return 0;

        var tableIdx = creatureTypeId == 42 ? 23 : creatureTypeId - 1;
        return content.Catalog.Tables.Combat.MonsterScaleTable[tableIdx];
    }
}
