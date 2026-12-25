namespace ArenaRE;

/// <summary>Builds per-frame 3D voxel geometry for floors, ceilings, chasms, solid/dissolving walls, and delegated structures.</summary>
[Level]
public class LevelVulkanWorldBuilder(
    AppArenaContent content,
    WorldSession session,
    LevelVoxelGrid grid,
    LevelTextureBank textures,
    LevelRenderState renderState,
    LevelVulkanAssets assets,
    LevelVulkanWorldStructureEmitter structures)
{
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

    /// <summary>Gets non-temp Classic wall faces that consumed a leaked pending temp-wall flat shade override.</summary>
    public IReadOnlyList<TempWallShadeLeak>? LiveLeakedWallShades => renderState.TempWalls.LeakedShades;

    /// <summary>Gets solid MAP1 wall cells whose top caps were drawn on the current Classic frame.</summary>
    public IReadOnlyList<ClassicSolidCapRecord>? LiveClassicSolidCaps => renderState.ClassicSolidCaps;

    /// <summary>Gets the virtual world elevation of the water or lava surface aligned to the area's chasm banks.</summary>
    public float ActiveChasmSurfaceUp =>
        !grid.Meta.HasCeiling || grid.Meta.IsOutdoorSky || grid.Meta.AreaKind is ArenaAreaKind.City or ArenaAreaKind.Wilderness
            ? (grid.Meta.AreaKind == ArenaAreaKind.Wilderness ? -30f : -62f)
            : -46f;

    /// <summary>Rebuilds all visible voxel geometry around <paramref name="camera"/> into reusable host vertex buffers.</summary>
    public void Build(
        in InterpolatedCameraPose camera, int detailRings, float interpAlpha, in ModernLightSnapshot light,
        in ModernVoxelPlanes planes, LevelRenderSnapshot snapshot, ReadOnlySpan<GpuPointLight> pointLights,
        bool isModernUiActive, bool allowClassicWallClip, out float maxDrawDist)
    {
        opaqueVerts.Clear();
        maskedVerts.Clear();
        var surfaceLight = light.Surface;
        opaqueVerts.SetClassicWallState(allowClassicWallClip, in camera, snapshot, in surfaceLight, pointLights);
        maskedVerts.SetClassicWallState(allowClassicWallClip, in camera, snapshot, in surfaceLight, pointLights);
        activeChasmTexId = 0u;
        activeChasmShadeRow = 0u;

        var ctx = BuildFrameContext(in camera, detailRings, interpAlpha, in light, allowClassicWallClip);
        var allowSubmergedCeiling = isModernUiActive || ctx.Camera.EyeUp > 0f;
        var ceilPlaneH = !isModernUiActive
            && light.SkyWater.CeilingPlaneHeight > 0
            && light.SkyWater.CeilingPlaneHeight < ctx.Area.CeilH
                ? light.SkyWater.CeilingPlaneHeight
                : ctx.Area.CeilH;
        maxDrawDist = ctx.Area.DrawRings * (float)LevelVoxelGrid.TileUnits;
        var wallRings = !isModernUiActive && ctx.Camera.EyeUp < 0f
            ? Math.Max(1, ctx.Area.DrawRings >> 1)
            : ctx.Area.DrawRings;
        EmitVisibleCellGrid(in ctx, in planes, allowSubmergedCeiling, wallRings, ceilPlaneH, out var sawWater, out var sawLava);
        LevelVulkanChasmEmitter.ResolveActiveBackdrop(
            assets, in ctx, in light, sawWater, sawLava, out activeChasmTexId, out activeChasmShadeRow);

        if (ctx.Area.IsOutdoor && ctx.Camera.EyeUp > 0f)
            LevelVulkanHorizonGroundEmitter.EmitOutdoorHorizonGround(opaqueVerts, assets, snapshot, in ctx, activeChasmTexId != 0u);
    }

    private void EmitVisibleCellGrid(
        in WorldBuildContext ctx, in ModernVoxelPlanes planes, bool allowSubmergedCeiling,
        int wallRings, int ceilPlaneH, out bool sawWater, out bool sawLava)
    {
        sawWater = false;
        sawLava = false;
        var minCol = Math.Max(0, ctx.Camera.PlayerCol - ctx.Area.DrawRings);
        var maxCol = Math.Min(ctx.Area.MapW - 1, ctx.Camera.PlayerCol + ctx.Area.DrawRings);
        var minRow = Math.Max(0, ctx.Camera.PlayerRow - ctx.Area.DrawRings);
        var maxRow = Math.Min(ctx.Area.MapD - 1, ctx.Camera.PlayerRow + ctx.Area.DrawRings);

        for (var row = minRow; row <= maxRow; row++)
        {
            var rowBase = row << 7;

            for (var col = minCol; col <= maxCol; col++)
            {
                var emitWalls = Math.Max(Math.Abs(col - ctx.Camera.PlayerCol), Math.Abs(row - ctx.Camera.PlayerRow)) <= wallRings;
                EmitCell(
                    in ctx, in planes, allowSubmergedCeiling, emitWalls, ceilPlaneH, col, row, rowBase | col, ref sawWater, ref sawLava);
            }
        }
    }

    /// <summary>Captures chasm animation frame, water shade row, backdrop chasm kind, ceiling height, and temp walls.</summary>
    public (
        int ChasmAnimFrame,
        int CachedWaterShadeRow,
        byte BackdropChasmKind,
        short CeilingPlaneHeight,
        bool FloorUsedNormalLight,
        TempWallEntry[] TempWalls,
        int ActiveTempWallCount)
        CaptureRenderCarryoverAndTempWalls()
    {
        var renderCarry = session.State.Carryover.Render;
        return (
            renderCarry.ChasmAnimFrame,
            renderCarry.CachedWaterShadeRow,
            renderState.TexCache.LastBackdropChasmKind,
            renderState.TexCache.LastCeilingPlaneHeight,
            renderState.TexCache.LastFrameFloorUsedClearLightTable,
            renderState.TempWalls.TempWalls,
            renderState.TempWalls.ActiveTempWallCount);
    }

    private WorldBuildContext BuildFrameContext(
        in InterpolatedCameraPose camera, int detailRings, float interpAlpha, in ModernLightSnapshot light, bool useClassicFaceCull)
    {
        var isOutdoor = !grid.Meta.HasCeiling
            || grid.Meta.IsOutdoorSky
            || grid.Meta.AreaKind is ArenaAreaKind.City or ArenaAreaKind.Wilderness;
        var hasCeiling = grid.Meta.HasCeiling && !(!isOutdoor && light.Fog.IsFogActive);
        var drawRings = Math.Clamp(detailRings, LevelRenderConstants.MinDetailRings, LevelRenderConstants.MaxDetailRings);
        var inf = grid.Meta.Inf;
        var ceilTexId = assets.ResolveWorldTexId(inf != null && inf.Metadata.CeilingTextureId > 0 ? inf.Metadata.CeilingTextureId : 1);
        var topTexId = assets.ResolveWorldTexId(inf != null && inf.Metadata.TopTextureId > 0 ? inf.Metadata.TopTextureId : 1);
        var waterShadeRow = Math.Clamp(light.SkyWater.CachedWaterShadeRow, 0, 14);

        return new(
            new(
                camera.CamX,
                camera.CamZ,
                (int)MathF.Floor(camera.CamX / LevelVoxelGrid.TileUnits),
                (int)MathF.Floor(camera.CamZ / LevelVoxelGrid.TileUnits),
                camera.EyeUp,
                interpAlpha,
                useClassicFaceCull),
            new(
                Math.Max(64, grid.Meta.CeilingHeight),
                Math.Clamp(grid.Meta.MapSize.X, 1, LevelVoxelGrid.GridDim),
                Math.Clamp(grid.Meta.MapSize.Y, 1, LevelVoxelGrid.GridDim),
                drawRings,
                hasCeiling,
                isOutdoor,
                grid.Meta.AreaKind == ArenaAreaKind.Wilderness),
            new(ceilTexId, topTexId, light.Surface.ChasmAnimFrame, waterShadeRow));
    }

    private void EmitCell(
        in WorldBuildContext ctx, in ModernVoxelPlanes planes, bool allowSubmergedCeiling,
        bool emitWalls, int ceilPlaneH, int col, int row, int cellIdx, ref bool sawWater, ref bool sawLava)
    {
        var floorWord = planes.FloorPlane[cellIdx];
        var wallWord = planes.WallPlane[cellIdx];
        var tempSlot = FindTempWallSlot(in planes, cellIdx);

        if (wallWord == 0 && tempSlot >= 0)
            wallWord = planes.TempWalls[tempSlot].SavedWallWord;

        EmitFloorAndCeiling(in ctx, allowSubmergedCeiling, ceilPlaneH, col, row, floorWord, wallWord, ref sawWater, ref sawLava);
        LevelVulkanChasmEmitter.EmitChasmBanks(opaqueVerts, maskedVerts, content, grid, assets, in ctx, in planes, col, row, floorWord);

        if (!emitWalls)
            return;

        if (wallWord != 0 && (wallWord >> 12) != 0x8)
            EmitMap1Cell(in ctx, in planes, col, row, cellIdx, wallWord, tempSlot);

        if (ctx.Area.IsOutdoor && !ctx.Area.HasCeiling)
        {
            var upperWord = planes.CeilingPlane[cellIdx];

            if (upperWord != 0)
                structures.EmitUpperMap2Cell(opaqueVerts, in ctx, col, row, upperWord);
        }
    }

    private void EmitFloorAndCeiling(
        in WorldBuildContext ctx, bool allowSubmergedCeiling, int ceilPlaneH,
        int col, int row, ushort floorWord, ushort wallWord, ref bool sawWater, ref bool sawLava)
    {
        var x0 = col * (float)LevelVoxelGrid.TileUnits;
        var x1 = x0 + LevelVoxelGrid.TileUnits;
        var z0 = row * (float)LevelVoxelGrid.TileUnits;
        var z1 = z0 + LevelVoxelGrid.TileUnits;
        var floorHi = floorWord >> 8;

        if (floorHi < 0x0C)
        {
            if (ctx.Camera.EyeUp > 0f)
            {
                var floorTex = assets.ResolveWorldTexId(floorHi + 1);
                opaqueVerts.AddHorizontalTile(x0, x1, z0, z1, 0f, 0f, 64f, 0f, 64f, swapUvAxes: true, floorTex, 0u);
            }
        }
        else
        {
            LevelVulkanChasmEmitter.EmitChasmFloor(
                opaqueVerts, grid, assets, in ctx, x0, x1, z0, z1, floorHi, ref sawWater, ref sawLava);

            if (ctx.Camera.EyeUp < 0f && IsSolidOpaqueWall(wallWord))
            {
                var subTexId = LevelVulkanChasmEmitter.ResolveSubmergedCapTexId(grid, textures, assets, in ctx, floorHi);
                opaqueVerts.AddHorizontalTile(
                    x0, x1, z0, z1, 0f, 0f, 64f, 0f, 64f, swapUvAxes: true, subTexId, GpuWorldVertex.FlagFullbright);
            }
        }

        if (ctx.Area.HasCeiling && allowSubmergedCeiling)
        {
            if (ctx.Camera.EyeUp < ceilPlaneH)
            {
                var ceilFlags = ceilPlaneH < ctx.Area.CeilH ? GpuWorldVertex.FlagBackgroundDepth : 0u;

                if (ctx.Camera.UseClassicFaceCull
                    && !ctx.Area.IsOutdoor
                    && (int)MathF.Round(ctx.Camera.EyeUp) == 50
                    && ceilPlaneH > 50
                    && ceilPlaneH != 100)
                {
                    var scaleByte = (uint)Math.Clamp((int)MathF.Round((50f / (ceilPlaneH - 50f)) * 255f), 1, 255);
                    ceilFlags |= GpuWorldVertex.FlagCeilingLightUsesFloorScale | (scaleByte << 8);
                }

                opaqueVerts.AddHorizontalTile(
                    x0, x1, z0, z1, ceilPlaneH, 0f, 64f, 0f, 64f, swapUvAxes: true, ctx.Surface.CeilTexId, ceilFlags);
            }
            else if (ctx.Camera.UseClassicFaceCull && !ctx.Area.IsOutdoor)
            {
                var maxDist = ctx.Area.DrawRings * (float)LevelVoxelGrid.TileUnits;
                var jumpCeilH = ctx.Camera.EyeUp + MathF.Max(16f, maxDist * 0.064f);
                var uPin = (((int)ctx.Camera.CamX >> 1) & 63) + 0.5f;
                var vPin = (((int)ctx.Camera.CamZ >> 1) & 63) + 0.5f;
                opaqueVerts.AddHorizontalTile(
                    x0, x1, z0, z1, jumpCeilH, uPin, uPin, vPin, vPin, swapUvAxes: true, ctx.Surface.CeilTexId,
                    GpuWorldVertex.FlagHasShadeOverride | GpuWorldVertex.FlagBackgroundDepth);
            }
        }
    }

    private void EmitMap1Cell(
        in WorldBuildContext ctx, in ModernVoxelPlanes planes, int col, int row, int cellIdx, ushort wallWord, int tempSlot)
    {
        var loByte = (byte)(wallWord & 0xFF);
        var hiByte = (byte)(wallWord >> 8);
        var corners = content.Catalog.Tables.Domains.Media.Renderer.Voxels.WallCornerTable;

        if ((wallWord & 0x8000) == 0)
        {
            if (loByte == hiByte)
                EmitSolidWallCell(in ctx, in planes, corners, col, row, loByte & 0x3F, tempSlot);
            else structures.EmitRaisedBlockCell(opaqueVerts, maskedVerts, in ctx, corners, col, row, loByte, hiByte);

            return;
        }

        structures.EmitSpecialMap1Cell(opaqueVerts, maskedVerts, in ctx, corners, col, row, cellIdx, wallWord, loByte, hiByte);
    }

    private void EmitSolidWallCell(
        in WorldBuildContext ctx, in ModernVoxelPlanes planes, short[] corners, int col, int row, int rawTexId, int tempSlot)
    {
        var texId = assets.ResolveWorldTexId(rawTexId);
        uint flags = 0u;
        var dst = opaqueVerts;

        if (tempSlot >= 0)
        {
            var tw = planes.TempWalls[tempSlot];
            var shade = (uint)Math.Clamp(tw.ShadeStep, 0, LevelRenderConstants.TempWallMaxFadeStep);
            flags = GpuWorldVertex.FlagHasShadeOverride | (shade << 8);
        }

        for (var side = 0; side < 4; side++)
        {
            StepSide(col, row, side, out var nbCol, out var nbRow);
            var nbWord = grid.InBounds(nbCol, nbRow) ? planes.WallPlane[(nbRow << 7) | nbCol] : (ushort)0;

            if (tempSlot < 0 && LevelRenderMath.IsNeighborOccluding(nbWord))
                continue;

            if (!LevelVulkanWorldGeometry.TryResolveWallSegment(
                    corners, col, row, 0, side, side, out var x0, out var z0, out var x1, out var z1))
                continue;

            var normal = LevelVulkanWorldGeometry.GetCardinalNormal(side);

            if (LevelVulkanWorldGeometry.IsCardinalFaceCulled(in ctx, x0, z0, x1, z1, side, normal))
                continue;

            var faceFlags = flags;

            if (tempSlot < 0
                && ctx.Camera.UseClassicFaceCull
                && planes.TryGetLeakedWallShade((row << 7) | col, side, out var leakedShade))
            {
                faceFlags = GpuWorldVertex.FlagHasShadeOverride | ((uint)leakedShade << 8);
            }

            dst.AddVerticalQuad(x0, z0, x1, z1, 0f, ctx.Area.CeilH, 0f, 64f, 0f, 64f, normal, texId, faceFlags);
        }

        if (ctx.Camera.EyeUp > ctx.Area.CeilH)
            structures.EmitSolidWallTopCap(opaqueVerts, in ctx, in planes, col, row, texId);
    }

    private static int FindTempWallSlot(in ModernVoxelPlanes planes, int cellIdx)
    {
        if (planes.ActiveTempWallCount <= 0 || planes.TempWalls.Length == 0)
            return -1;

        var limit = Math.Min(planes.TempWalls.Length, LevelRenderConstants.MaxTempWallAnims);

        for (var i = 0; i < limit; i++)
        {
            if (planes.TempWalls[i].Active && planes.TempWalls[i].CellIndex == cellIdx)
                return i;
        }

        return -1;
    }

    private static bool IsSolidOpaqueWall(ushort wallWord) =>
        (wallWord & 0x8000) == 0 && wallWord != 0 && (wallWord & 0xFF) == (wallWord >> 8);

    private static void StepSide(int col, int row, int side, out int nbCol, out int nbRow)
    {
        nbCol = side switch { 1 => col + 1, 3 => col - 1, _ => col };
        nbRow = side switch { 0 => row - 1, 2 => row + 1, _ => row };
    }
}
