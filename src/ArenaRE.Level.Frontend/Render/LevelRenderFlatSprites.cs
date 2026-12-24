namespace ArenaRE;

/// <summary>Renders static map flats, perched floor flats, one-shot effect flats, projectiles, and loot piles.</summary>
[Level]
public class LevelRenderFlatSprites(
    WorldSession session,
    LevelVoxelGrid grid,
    LevelTextureBank textures,
    LevelClassicLightEngine lightEngine,
    LevelClassicRasterizer rasterizer,
    LevelRenderState state,
    LevelRenderConfigState config,
    LevelRenderPicker picker)
{
    /// <summary>Draws a static map flat or effect flat Ent in the active ring pass.</summary>
    public void DrawStaticFlatEnt(
        ClassicFramebuffer framebuffer,
        int col,
        int row,
        int cellIdx,
        int bagIndex,
        EntMutIdx ent,
        bool wallPass)
    {
        if ((ent.Flags & LevelEntFlags.EffectFlat) != 0)
        {
            if (wallPass)
                DrawEffectFlatEnt(framebuffer, ent);

            return;
        }

        var flatIdx = ent.FlatIndex;
        var wallWord = grid.WallPlane[cellIdx];
        var isWallPlaneFlat = (wallWord >> 12) == 0x8;

        if (isWallPlaneFlat)
        {
            if (IsWallFlatOccludedByNeighbors(col, row))
                return;

            if ((wallWord & 0x0200) == 0)
                flatIdx = wallWord & 0xFF;
        }

        var stackSlot = isWallPlaneFlat ? SpriteScalerStackSlot.WallPlaneFlat : SpriteScalerStackSlot.FloorPlaneFlat;
        DrawMapFlatSprite(framebuffer, col, row, flatIdx, -ent.Position.Z, wallPass, bagIndex, stackSlot);
    }

    /// <summary>Draws a perched floor-plane prop elevated above solid walls or raised blocks.</summary>
    public void DrawPerchedFloorFlat(ClassicFramebuffer framebuffer, int col, int row, int cellIdx, int floorFlatLow)
    {
        var wallWord = grid.WallPlane[cellIdx];
        var elevation = 0;
        var flatIdx = floorFlatLow;

        if ((wallWord & 0x8000) == 0 && wallWord != 0)
        {
            elevation = (wallWord & 0xFF) != (wallWord >> 8)
                ? grid.GetWallTopHeight(wallWord)
                : state.Frame.World.CeilingHeight;
            flatIdx = Math.Max(0, flatIdx - 1);
        }

        DrawMapFlatSprite(framebuffer, col, row, flatIdx, -elevation, true, -1, SpriteScalerStackSlot.FloorPlaneFlat);
    }

    /// <summary>Draws a static map flat sprite and records its screen-space pick region.</summary>
    public void DrawMapFlatSprite(
        ClassicFramebuffer framebuffer, int col, int row, int flatIdx, int baseYWorld,
        bool wallPass, int bagIndex, SpriteScalerStackSlot stackSlot)
    {
        var infFlats = grid.Meta.Inf?.Flats;

        if (infFlats == null || (uint)flatIdx >= (uint)infFlats.Count)
            return;

        var def = infFlats[flatIdx];

        if ((def.YOffset > 0) == wallPass)
            return;

        var asset = textures.GetFlatSprite(flatIdx);

        if (asset == null || asset.Frames.Count == 0)
            return;

        var worldX = (col << 7) + 64;
        var worldZ = (row << 7) + 64;
        var (rotX, rotZ) = rasterizer.RotateXZ(
            state.Frame.Pose.Heading, (short)(worldX - state.Frame.Pose.CamX), (short)(worldZ - state.Frame.Pose.CamZ));

        if (rotZ <= LevelRasterConstants.SpriteMinDepth
            || (Math.Abs(rotX) >= LevelRenderConstants.FlatWideCullX && rotZ < LevelRenderConstants.FlatWideCullZ))
            return;

        var relBaseY = baseYWorld + (int)def.YOffset + (def.IsHanging ? -state.Frame.World.CeilingHeight : 0) + state.Frame.Pose.EyeHeight;
        var animTick = config.Options.DosFrameCounter >= 0 ? (uint)config.Options.DosFrameCounter : session.Clock.PitTicks;
        var spriteFrame = asset.Frames[asset.Frames.Count > 1 ? (int)((animTick & 0xFFu) % (uint)asset.Frames.Count) : 0];
        var projIn = new SpriteProjectionInput(rotX, rotZ, relBaseY, spriteFrame.Size.X, spriteFrame.Size.Y);

        if (!LevelSpriteProjectionMath.ComputeFlatProjection(
                in projIn, in state.Frame.Pose.Camera, def.IsQuarterDepth, def.IsDoubleScale,
                0, asset.IsPackedDfa, rasterizer.ClipBottom - 1, out var projRect))
            return;

        DrawProjectedMapFlat(
            framebuffer, col, row, flatIdx, baseYWorld, bagIndex, stackSlot,
            in def, asset, in spriteFrame, worldX, worldZ, rotZ, in projRect);
    }

    /// <summary>Draws an active spell or arrow projectile Ent and advances its draw-synced animation frame.</summary>
    public void DrawProjectileEnt(ClassicFramebuffer framebuffer, EntMutIdx ent, bool isPreLaunch)
    {
        if (!isPreLaunch && (ent.Flags & LevelEntFlags.Invisible) != 0)
            return;

        var asset = ResolveProjectileAsset(ent);

        if (asset == null || asset.Frames.Count == 0)
            return;

        var (rotX, rotZ) = rasterizer.RotateXZ(
            state.Frame.Pose.Heading,
            (short)(ent.Position.X - state.Frame.Pose.CamX),
            (short)(ent.Position.Y - state.Frame.Pose.CamZ));

        if (rotZ > LevelRasterConstants.SpriteMinDepth)
        {
            var spriteFrame = asset.GetFrame(ent.AnimFrame % asset.Frames.Count);
            var relBaseY = -ent.Position.Z + state.Frame.Pose.EyeHeight;
            var isQuarterDepth = grid.Meta.EffectFlatsQuarterDepth && ent.SpellId >= 0 && ent.FlatIndex is >= 0 and < 12;
            var projIn = new SpriteProjectionInput(rotX, rotZ, relBaseY, spriteFrame.Size.X, spriteFrame.Size.Y);

            if (LevelSpriteProjectionMath.ComputeFramedSpriteProjection(
                    in projIn, in state.Frame.Pose.Camera, isQuarterDepth,
                    ent.SpellId < 0 ? 0x0400 : 0, false, LevelRasterConstants.DefaultActorHeightScale, out var projRect))
            {
                var fullbright = ent.SpellId >= 0 || state.Frame.Light.IsFullDaylight;
                var shadeRow = EvaluateFlatShade(ent.Position.X, ent.Position.Y, fullbright, false);

                if (shadeRow >= 0)
                    DrawProjectedFramedEnt(framebuffer, ent, asset, in spriteFrame, rotZ, in projRect, fullbright, shadeRow);
            }
        }

        if (config.Options.StepEffectFlatsOnDraw)
        {
            ent.AnimFrame++;

            if (ent.AnimFrame >= asset.Frames.Count)
                ent.AnimFrame = 0;
        }
    }

    /// <summary>Draws a dropped loot pile, chest, or quest key Ent and records its screen-space pick region.</summary>
    public void DrawLootEnt(ClassicFramebuffer framebuffer, int bagIndex, EntMutIdx ent)
    {
        var worldX = ent.Position.X;
        var worldZ = ent.Position.Y;
        var isFloorPlaneFlat = ent.LootPile?.IsFloorPlaneFlat == true;

        if (!isFloorPlaneFlat && IsWallFlatOccludedByNeighbors(worldX >> 7, worldZ >> 7))
            return;

        var (rotX, rotZ) = rasterizer.RotateXZ(
            state.Frame.Pose.Heading, (short)(worldX - state.Frame.Pose.CamX), (short)(worldZ - state.Frame.Pose.CamZ));

        if (rotZ <= LevelRasterConstants.SpriteMinDepth
            || (Math.Abs(rotX) >= LevelRenderConstants.FlatWideCullX && rotZ < LevelRenderConstants.FlatWideCullZ))
            return;

        var asset = textures.GetFlatSprite(ent.FlatIndex) ?? textures.GetCorpseFlatSprite();

        if (asset == null || asset.Frames.Count == 0)
            return;

        var infFlats = grid.Meta.Inf?.Flats;
        InfFlatEntry? def = infFlats != null && (uint)ent.FlatIndex < (uint)infFlats.Count ? infFlats[ent.FlatIndex] : null;
        var fullbright = (def?.IsFullbright ?? false) || state.Frame.Light.IsFullDaylight;
        var shadeRow = EvaluateFlatShade(worldX, worldZ, fullbright, def?.IsTranslucent ?? false);

        if (shadeRow < 0)
            return;

        var spriteFrame = asset.Frames[asset.Frames.Count > 1 ? (int)((session.Clock.PitTicks >> 1) % asset.Frames.Count) : 0];
        var relBaseY = -ent.Position.Z + (def.HasValue ? (int)def.Value.YOffset : 0) + state.Frame.Pose.EyeHeight;
        var projIn = new SpriteProjectionInput(rotX, rotZ, relBaseY, spriteFrame.Size.X, spriteFrame.Size.Y);

        if (!LevelSpriteProjectionMath.ComputeFlatProjection(
                in projIn, in state.Frame.Pose.Camera, def?.IsQuarterDepth ?? false, def?.IsDoubleScale ?? false,
                0, asset.IsPackedDfa, rasterizer.ClipBottom - 1, out var projRect))
            return;

        var isPacked = !asset.IsPackedDfa && asset.BitsPerPixel != 8;
        var stackSlot = isFloorPlaneFlat
            ? SpriteScalerStackSlot.FloorPlaneFlat
            : SpriteScalerStackSlot.WallPlaneFlat;
        var blit = new SpriteBlitParams(
            new(projRect.ScreenX, projRect.ScreenY, projRect.DstWidth, projRect.DstHeight, spriteFrame.Size.X, spriteFrame.Size.Y),
            new(false, fullbright, def?.IsTranslucent ?? false, def?.IsReflectPuddle ?? false, isPacked, stackSlot),
            new(shadeRow, state.Frame.World.LightTable, 0, 0, 0));
        DrawClippedAboveBottomRow(framebuffer, spriteFrame.Pixels, in blit);
        picker.RecordSpritePickHit(
            Classic3DPickKind.LootPile, bagIndex, new(worldX >> 7, worldZ >> 7), ent.FlatIndex, ent.Position, rotZ, in projRect);
    }

    /// <summary>Returns whether a wall-plane flat at <c>(col, row)</c> is hidden behind two adjacent player-facing opaque walls.</summary>
    public bool IsWallFlatOccludedByNeighbors(int col, int row)
    {
        var nsRow = row >= state.Frame.Pose.PlayerRow ? row - 1 : row + 1;
        var ewCol = col >= state.Frame.Pose.PlayerCol ? col - 1 : col + 1;
        return IsOpaqueWallNeighbor(col, nsRow) && IsOpaqueWallNeighbor(ewCol, row);
    }

    /// <summary>Returns whether <c>(col, row)</c> holds an opaque solid wall or diagonal wall neighbor.</summary>
    public bool IsOpaqueWallNeighbor(int col, int row)
    {
        if ((uint)col >= (uint)state.Frame.World.MapWidth || (uint)row >= (uint)state.Frame.World.MapDepth)
            return false;

        var nb = grid.WallPlane[(row << 7) | col];
        return (byte)(nb & 0xFF) == (byte)(nb >> 8) && ((short)nb > 0 || (nb >> 12) == 0xD);
    }

    private void DrawEffectFlatEnt(ClassicFramebuffer framebuffer, EntMutIdx ent)
    {
        if (ent.AnimFrame < 0)
        {
            if (config.Options.StepEffectFlatsOnDraw)
                ent.AnimFrame = 0;

            return;
        }

        var asset = textures.GetEffectFlatSprite(ent.FlatIndex);

        if (asset == null || asset.Frames.Count == 0 || (uint)ent.AnimFrame >= (uint)asset.Frames.Count)
            return;

        var worldX = ent.Position.X;
        var worldZ = ent.Position.Y;
        var (rotX, rotZ) = rasterizer.RotateXZ(
            state.Frame.Pose.Heading, (short)(worldX - state.Frame.Pose.CamX), (short)(worldZ - state.Frame.Pose.CamZ));

        if (rotZ > LevelRasterConstants.SpriteMinDepth)
        {
            var spriteFrame = asset.Frames[ent.AnimFrame];
            var relBaseY = -ent.Position.Z + state.Frame.Pose.EyeHeight;
            var projIn = new SpriteProjectionInput(rotX, rotZ, relBaseY, spriteFrame.Size.X, spriteFrame.Size.Y);

            if (LevelSpriteProjectionMath.ComputeFramedSpriteProjection(
                    in projIn, in state.Frame.Pose.Camera, false, 0, false,
                    LevelRasterConstants.DefaultActorHeightScale, out var projRect))
            {
                var isLitHitSplatter = ent.FlatIndex is 0x18 or 0x19 or 0x1A;
                var fullbright = !isLitHitSplatter || state.Frame.Light.IsFullDaylight;
                var shadeRow = fullbright ? 0 : lightEngine.EvaluateLightAt(worldX, worldZ, -1, false);
                DrawProjectedFramedEnt(framebuffer, ent, asset, in spriteFrame, rotZ, in projRect, fullbright, shadeRow);
            }
        }

        if (config.Options.StepEffectFlatsOnDraw)
        {
            ent.AnimFrame++;

            if (ent.AnimFrame >= asset.Frames.Count
                && state.TempWalls.PendingEffectRemovalCount < state.TempWalls.PendingEffectRemovals.Length)
                state.TempWalls.PendingEffectRemovals[state.TempWalls.PendingEffectRemovalCount++] = ent;
        }
    }

    private void DrawProjectedMapFlat(
        ClassicFramebuffer framebuffer, int col, int row, int flatIdx, int baseYWorld, int bagIndex,
        SpriteScalerStackSlot stackSlot, in InfFlatEntry def, LevelSpriteAsset asset,
        in LevelSpriteFrame spriteFrame, int worldX, int worldZ, short rotZ, in ProjectedSpriteRect projRect)
    {
        if (grid.Meta.AreaKind != ArenaAreaKind.City
            && asset.IsPackedDfa
            && spriteFrame.Pixels.Length > WorldRenderCarryover.ScratchTierBaseOffset)
        {
            session.State.Carryover.Render.CaptureScratchTierWindow(
                spriteFrame.Pixels, WorldRenderCarryover.ScratchTierBaseOffset);
        }

        var fullbright = def.IsFullbright || state.Frame.Light.IsFullDaylight;
        var shadeRow = EvaluateFlatShade(worldX, worldZ, fullbright, def.IsTranslucent);

        if (shadeRow < 0)
            return;

        var blit = new SpriteBlitParams(
            new(projRect.ScreenX, projRect.ScreenY, projRect.DstWidth, projRect.DstHeight, spriteFrame.Size.X, spriteFrame.Size.Y),
            new(false, fullbright, def.IsTranslucent, def.IsReflectPuddle, !asset.IsPackedDfa && asset.BitsPerPixel != 8, stackSlot),
            new(shadeRow, state.Frame.World.LightTable, 0, 0, 0));
        DrawClippedAboveBottomRow(framebuffer, spriteFrame.Pixels, in blit);
        picker.RecordSpritePickHit(
            Classic3DPickKind.StaticFlat, bagIndex, new(col, row), flatIdx, new(worldX, worldZ, -baseYWorld), rotZ, in projRect);
    }

    private void DrawProjectedFramedEnt(
        ClassicFramebuffer framebuffer, EntMutIdx ent, LevelSpriteAsset asset,
        in LevelSpriteFrame spriteFrame, short rotZ, in ProjectedSpriteRect projRect, bool fullbright, int shadeRow)
    {
        if (grid.Meta.AreaKind != ArenaAreaKind.City && spriteFrame.PackedScratchTierSlice is { Length: > 0 } tierSlice)
            session.State.Carryover.Render.CaptureScratchTierWindow(tierSlice, 0);

        var blit = new SpriteBlitParams(
            new(projRect.ScreenX, projRect.ScreenY, projRect.DstWidth, projRect.DstHeight, spriteFrame.Size.X, spriteFrame.Size.Y),
            new(false, fullbright, false, false, !asset.IsPackedDfa && asset.BitsPerPixel != 8),
            new(shadeRow, state.Frame.World.LightTable, 0, 0, 0));
        rasterizer.DrawScaledSprite(framebuffer, spriteFrame.Pixels, in blit);
        picker.RecordSpritePickHit(
            Classic3DPickKind.None, -1, new(ent.Position.X >> 7, ent.Position.Y >> 7),
            ent.FlatIndex, ent.Position, rotZ, in projRect);
    }

    private int EvaluateFlatShade(int worldX, int worldZ, bool fullbright, bool isTranslucent)
    {
        var shadeRow = fullbright ? 0 : lightEngine.EvaluateLightAt(worldX, worldZ, -1, false);

        if (!fullbright && !isTranslucent && state.Frame.Light.LightRowLimit > 0
            && shadeRow >= state.Frame.Light.LightRowLimit)
            return -1;

        return shadeRow;
    }

    private LevelSpriteAsset? ResolveProjectileAsset(EntMutIdx ent)
    {
        if (ent.SpellId < 0)
            return textures.GetProjectileSprite(LevelTextureBank.ArrowMissileFlatIndex, false);

        if (ent.FlatIndex >= 0 && ent.FlatIndex < LevelTextureBank.EffectFlatCount)
            return textures.GetEffectFlatSprite(ent.FlatIndex);

        var spell = session.State.Archive.TryGetSpell(ent.SpellId);
        var element = spell.HasValue ? (int)spell.Value.Element : 0;
        return textures.GetProjectileSprite(element, ent.AnimTimer <= 2);
    }

    private void DrawClippedAboveBottomRow(ClassicFramebuffer framebuffer, ReadOnlySpan<byte> pixels, in SpriteBlitParams blit)
    {
        var savedClipBottom = rasterizer.ClipBottom;
        rasterizer.ClipBottom = savedClipBottom - 1;
        rasterizer.DrawScaledSprite(framebuffer, pixels, in blit);
        rasterizer.ClipBottom = savedClipBottom;
    }
}
