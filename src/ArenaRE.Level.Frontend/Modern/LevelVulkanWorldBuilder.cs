namespace ArenaRE;

/// <summary>Builds per-frame 3D voxel geometry for floors, ceilings, chasms, solid/dissolving walls, and delegated structures.</summary>
[Level]
public class LevelVulkanWorldBuilder(
    AppArenaContent content,
    WorldSession session,
    LevelVoxelGrid grid,
    LevelTextureBank textures,
    LevelClassicLightEngine lightEngine,
    LevelRenderState renderState,
    LevelVulkanAssets assets,
    LevelVulkanWorldStructureEmitter structures)
{
    private const float ChasmDryFloorUp = -98f;
    private const float ChasmBankTopUp = 2f;
    private const float ChasmBankBotUp = -98f;

    private readonly GpuWorldVertexBuffer opaqueVerts = new();
    private readonly GpuWorldVertexBuffer maskedVerts = new();
    private uint activeChasmTexId;
    private uint activeChasmShadeRow;

    /// <summary>Gets the opaque world vertices generated for the current frame.</summary>
    public ReadOnlySpan<GpuWorldVertex> OpaqueVertices => opaqueVerts.Span;

    /// <summary>Gets the alpha-tested / masked world vertices generated for the current frame.</summary>
    public ReadOnlySpan<GpuWorldVertex> MaskedVertices => maskedVerts.Span;

    /// <summary>Gets the active animated water/lava backdrop GPU texture ID for the visible area, or 0 when dry.</summary>
    public uint ActiveChasmTexId => activeChasmTexId;

    /// <summary>Gets the active chasm backdrop light-table shade row (0..14) or 255 for fullbright lava.</summary>
    public uint ActiveChasmShadeRow => activeChasmShadeRow;

    /// <summary>Gets the virtual world elevation of the water or lava surface aligned to the area's chasm banks.</summary>
    public float ActiveChasmSurfaceUp =>
        !grid.Meta.HasCeiling || grid.Meta.IsOutdoorSky || grid.Meta.AreaKind is ArenaAreaKind.City or ArenaAreaKind.Wilderness
            ? (grid.Meta.AreaKind == ArenaAreaKind.Wilderness ? -30f : -62f)
            : -46f;

    /// <summary>Rebuilds all visible voxel geometry around <paramref name="camera"/> into reusable host vertex buffers.</summary>
    public void Build(in InterpolatedCameraPose camera, int detailRings, float interpAlpha, out float maxDrawDist)
    {
        opaqueVerts.Clear();
        maskedVerts.Clear();
        activeChasmTexId = 0u;
        activeChasmShadeRow = 0u;

        var ctx = BuildFrameContext(in camera, detailRings, interpAlpha);
        maxDrawDist = ctx.DrawRings * (float)LevelVoxelGrid.TileUnits;

        var minCol = Math.Max(0, ctx.PlayerCol - ctx.DrawRings);
        var maxCol = Math.Min(ctx.MapW - 1, ctx.PlayerCol + ctx.DrawRings);
        var minRow = Math.Max(0, ctx.PlayerRow - ctx.DrawRings);
        var maxRow = Math.Min(ctx.MapD - 1, ctx.PlayerRow + ctx.DrawRings);
        var sawWater = false;
        var sawLava = false;

        for (var row = minRow; row <= maxRow; row++)
        {
            var rowBase = row << 7;

            for (var col = minCol; col <= maxCol; col++)
                EmitCell(in ctx, col, row, rowBase | col, ref sawWater, ref sawLava);
        }

        ResolveActiveChasmBackdrop(in ctx, sawWater, sawLava);

        if (ctx.IsOutdoor && ctx.EyeUp > 0f)
            structures.EmitOutdoorHorizonGround(opaqueVerts, in ctx, activeChasmTexId != 0u);
    }

    private WorldBuildContext BuildFrameContext(in InterpolatedCameraPose camera, int detailRings, float interpAlpha)
    {
        var isOutdoor = !grid.Meta.HasCeiling
            || grid.Meta.IsOutdoorSky
            || grid.Meta.AreaKind is ArenaAreaKind.City or ArenaAreaKind.Wilderness;
        var drawRings = Math.Clamp(detailRings, LevelRenderConstants.MinDetailRings, LevelRenderConstants.MaxDetailRings);
        var inf = grid.Meta.Inf;
        var ceilTexId = assets.ResolveWorldTexId(inf != null && inf.Metadata.CeilingTextureId > 0 ? inf.Metadata.CeilingTextureId : 1);
        var topTexId = assets.ResolveWorldTexId(inf != null && inf.Metadata.TopTextureId > 0 ? inf.Metadata.TopTextureId : 1);
        var renderCarry = session.State.Carryover.Render;
        var waterShadeRow = !isOutdoor
            ? renderCarry.CachedWaterShadeRow
            : (!lightEngine.IsFullDaylight ? Math.Clamp(lightEngine.SkyLightLevel >> 8, 0, 14) : 0);

        return new(
            camera.CamX, camera.CamZ,
            (int)MathF.Floor(camera.CamX / LevelVoxelGrid.TileUnits),
            (int)MathF.Floor(camera.CamZ / LevelVoxelGrid.TileUnits),
            camera.EyeUp, Math.Max(64, grid.Meta.CeilingHeight),
            Math.Clamp(grid.Meta.MapSize.X, 1, LevelVoxelGrid.GridDim),
            Math.Clamp(grid.Meta.MapSize.Y, 1, LevelVoxelGrid.GridDim),
            drawRings, grid.Meta.HasCeiling, isOutdoor,
            grid.Meta.AreaKind == ArenaAreaKind.Wilderness,
            ceilTexId, topTexId, renderCarry.ChasmAnimFrame, Math.Clamp(waterShadeRow, 0, 14), interpAlpha);
    }

    private void ResolveActiveChasmBackdrop(in WorldBuildContext ctx, bool sawWater, bool sawLava)
    {
        if (sawLava)
        {
            activeChasmTexId = assets.ResolveChasmAnimTexId(isLava: true, ctx.ChasmAnimFrame);
            activeChasmShadeRow = 255u;
            return;
        }

        if (sawWater)
        {
            activeChasmTexId = assets.ResolveChasmAnimTexId(isLava: false, ctx.ChasmAnimFrame);
            activeChasmShadeRow = (uint)ctx.WaterShadeRow;
        }
    }

    private void EmitCell(in WorldBuildContext ctx, int col, int row, int cellIdx, ref bool sawWater, ref bool sawLava)
    {
        var floorWord = grid.FloorPlane[cellIdx];
        var wallWord = grid.WallPlane[cellIdx];
        var tempSlot = FindTempWallSlot(cellIdx);

        if (wallWord == 0 && tempSlot >= 0)
            wallWord = renderState.TempWalls.TempWalls[tempSlot].SavedWallWord;

        EmitFloorAndCeiling(in ctx, col, row, floorWord, wallWord, ref sawWater, ref sawLava);
        EmitChasmBanks(in ctx, col, row, floorWord);

        if (wallWord != 0 && (wallWord >> 12) != 0x8)
            EmitMap1Cell(in ctx, col, row, cellIdx, wallWord, tempSlot);

        if (!ctx.HasCeiling)
        {
            var upperWord = grid.CeilingPlane[cellIdx];

            if (upperWord != 0)
                structures.EmitUpperMap2Cell(opaqueVerts, in ctx, col, row, upperWord);
        }
    }

    private void EmitFloorAndCeiling(
        in WorldBuildContext ctx, int col, int row, ushort floorWord, ushort wallWord, ref bool sawWater, ref bool sawLava)
    {
        var x0 = col * (float)LevelVoxelGrid.TileUnits;
        var x1 = x0 + LevelVoxelGrid.TileUnits;
        var z0 = row * (float)LevelVoxelGrid.TileUnits;
        var z1 = z0 + LevelVoxelGrid.TileUnits;
        var floorHi = floorWord >> 8;

        if (floorHi < 0x0C)
        {
            if (ctx.EyeUp > 0f)
            {
                var floorTex = assets.ResolveWorldTexId(floorHi + 1);
                opaqueVerts.AddHorizontalTile(x0, x1, z0, z1, 0f, 0f, 64f, 0f, 64f, swapUvAxes: true, floorTex, 0u);
            }
        }
        else
        {
            EmitChasmFloor(in ctx, x0, x1, z0, z1, floorHi, ref sawWater, ref sawLava);

            if (ctx.EyeUp < 0f && IsSolidOpaqueWall(wallWord))
            {
                var subTexId = ResolveSubmergedCapTexId(in ctx, floorHi);
                opaqueVerts.AddHorizontalTile(
                    x0, x1, z0, z1, 0f, 0f, 64f, 0f, 64f, swapUvAxes: true, subTexId, GpuWorldVertex.FlagFullbright);
            }
        }

        if (ctx.HasCeiling && ctx.EyeUp < ctx.CeilH)
            opaqueVerts.AddHorizontalTile(x0, x1, z0, z1, ctx.CeilH, 0f, 64f, 0f, 64f, swapUvAxes: true, ctx.CeilTexId, 0u);
    }

    private uint ResolveSubmergedCapTexId(in WorldBuildContext ctx, int floorHi)
    {
        if (textures.GetTopTexture64() != null)
            return ctx.TopTexId;

        var chasmTex = ResolveChasmTextureId(Math.Clamp(floorHi - 0x0C + 1, 1, 3));
        var bank = chasmTex > 0 ? (chasmTex - 1) / LevelRenderConstants.TexturesPerEmsBank : 0;
        return assets.ResolveWorldTexId(bank * LevelRenderConstants.TexturesPerEmsBank + 1);
    }

    private void EmitChasmFloor(
        in WorldBuildContext ctx, float x0, float x1, float z0, float z1, int floorHi, ref bool sawWater, ref bool sawLava)
    {
        if (floorHi == 0x0C)
        {
            if (ctx.EyeUp > ChasmDryFloorUp)
            {
                var dryTex = assets.ResolveWorldTexId(ResolveChasmTextureId(1));
                var dryFlags = GpuWorldVertex.FlagHasShadeOverride | (14u << 8);
                opaqueVerts.AddHorizontalTile(x0, x1, z0, z1, ChasmDryFloorUp, 0f, 64f, 0f, 64f, swapUvAxes: false, dryTex, dryFlags);
            }

            return;
        }

        if (!ctx.IsOutdoor && floorHi >= 0x0E)
            sawLava = true;
        else sawWater = true;
    }

    private void EmitChasmBanks(in WorldBuildContext ctx, int col, int row, ushort floorWord)
    {
        if ((floorWord >> 8) >= 0x0C)
            return;

        var corners = content.Catalog.Tables.Domains.Media.Renderer.Voxels.WallCornerTable;
        var transparent = !ctx.IsOutdoor || ctx.IsWilderness;
        var flags = GpuWorldVertex.FlagClampV | (transparent ? GpuWorldVertex.FlagTransparentZero : 0u);
        var dst = transparent ? maskedVerts : opaqueVerts;

        for (var side = 0; side < 4; side++)
        {
            StepSide(col, row, side, out var nbCol, out var nbRow);

            if (!grid.InBounds(nbCol, nbRow))
                continue;

            var nbHi = grid.FloorPlane[(nbRow << 7) | nbCol] >> 8;

            if (nbHi < 0x0C)
                continue;

            if (!LevelVulkanWorldGeometry.TryResolveWallSegment(
                    corners, col, row, 0, side, side, out var x0, out var z0, out var x1, out var z1))
                continue;

            var normal = LevelVulkanWorldGeometry.GetCardinalNormal(side);

            if ((ctx.CamX - x0) * normal.X + (ctx.CamZ - z0) * normal.Y <= 0f)
                continue;

            var texId = assets.ResolveWorldTexId(ResolveChasmTextureId(nbHi - 0x0C + 1));
            dst.AddVerticalQuad(x0, z0, x1, z1, ChasmBankBotUp, ChasmBankTopUp, 0f, 64f, 0f, 64f, normal, texId, flags);
        }
    }

    private void EmitMap1Cell(in WorldBuildContext ctx, int col, int row, int cellIdx, ushort wallWord, int tempSlot)
    {
        var loByte = (byte)(wallWord & 0xFF);
        var hiByte = (byte)(wallWord >> 8);
        var corners = content.Catalog.Tables.Domains.Media.Renderer.Voxels.WallCornerTable;

        if ((wallWord & 0x8000) == 0)
        {
            if (loByte == hiByte)
                EmitSolidWallCell(in ctx, corners, col, row, loByte & 0x3F, tempSlot);
            else structures.EmitRaisedBlockCell(opaqueVerts, maskedVerts, in ctx, corners, col, row, loByte, hiByte);

            return;
        }

        structures.EmitSpecialMap1Cell(opaqueVerts, maskedVerts, in ctx, corners, col, row, cellIdx, wallWord, loByte, hiByte);
    }

    private void EmitSolidWallCell(in WorldBuildContext ctx, short[] corners, int col, int row, int rawTexId, int tempSlot)
    {
        var texId = assets.ResolveWorldTexId(rawTexId);
        uint flags = 0u;
        var dst = opaqueVerts;

        if (tempSlot >= 0)
        {
            var tw = renderState.TempWalls.TempWalls[tempSlot];
            var shade = (uint)Math.Clamp(tw.ShadeStep, 0, LevelRenderConstants.TempWallMaxFadeStep);
            var dissolve = (uint)Math.Clamp(
                LevelRenderConstants.TempWallMaxFadeStep - tw.ShadeStep,
                0,
                LevelRasterConstants.DissolveFrameCount - 1);
            flags = GpuWorldVertex.FlagDissolve | GpuWorldVertex.FlagHasShadeOverride | (shade << 8) | (dissolve << 16);
            dst = maskedVerts;
        }

        for (var side = 0; side < 4; side++)
        {
            StepSide(col, row, side, out var nbCol, out var nbRow);
            var nbWord = grid.InBounds(nbCol, nbRow) ? grid.WallPlane[(nbRow << 7) | nbCol] : (ushort)0;

            if (tempSlot < 0 && LevelRenderMath.IsNeighborOccluding(nbWord))
                continue;

            if (!LevelVulkanWorldGeometry.TryResolveWallSegment(
                    corners, col, row, 0, side, side, out var x0, out var z0, out var x1, out var z1))
                continue;

            dst.AddVerticalQuad(
                x0, z0, x1, z1, 0f, ctx.CeilH, 0f, 64f, 0f, 64f, LevelVulkanWorldGeometry.GetCardinalNormal(side), texId, flags);
        }

        if (!ctx.HasCeiling || ctx.EyeUp > ctx.CeilH)
        {
            var x0 = col * (float)LevelVoxelGrid.TileUnits;
            var z0 = row * (float)LevelVoxelGrid.TileUnits;
            var capTex = textures.GetTopTexture64() != null ? ctx.TopTexId : texId;
            opaqueVerts.AddHorizontalTile(x0, x0 + 128f, z0, z0 + 128f, ctx.CeilH, 0f, 64f, 0f, 64f, swapUvAxes: false, capTex, 0u);
        }
    }

    private int FindTempWallSlot(int cellIdx)
    {
        if (renderState.TempWalls.ActiveTempWallCount <= 0)
            return -1;

        var arr = renderState.TempWalls.TempWalls;

        for (var i = 0; i < LevelRenderConstants.MaxTempWallAnims; i++)
        {
            if (arr[i].Active && arr[i].CellIndex == cellIdx)
                return i;
        }

        return -1;
    }

    private int ResolveChasmTextureId(int chasmKind)
    {
        if (grid.Meta.Inf == null)
            return 1;

        var meta = grid.Meta.Inf.Metadata;
        var id = chasmKind switch
        {
            1 => meta.DryChasmTextureId,
            2 => meta.WetChasmTextureId,
            3 => meta.LavaChasmTextureId,
            _ => 1,
        };
        return id > 0 ? id : 1;
    }

    private static bool IsSolidOpaqueWall(ushort wallWord) =>
        (wallWord & 0x8000) == 0 && wallWord != 0 && (wallWord & 0xFF) == (wallWord >> 8);

    private static void StepSide(int col, int row, int side, out int nbCol, out int nbRow)
    {
        nbCol = side switch { 1 => col + 1, 3 => col - 1, _ => col };
        nbRow = side switch { 0 => row - 1, 2 => row + 1, _ => row };
    }
}
