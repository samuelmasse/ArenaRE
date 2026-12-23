namespace ArenaRE;

/// <summary>Emits wrapped outdoor floor runs beyond active draw rings and a continuous horizon ground skirt.</summary>
public static class LevelVulkanHorizonGroundEmitter
{
    /// <summary>Emits wrapped outdoor ground tiles and distant ground skirt bands into <paramref name="opaqueVerts"/>.</summary>
    public static void EmitOutdoorHorizonGround(
        GpuWorldVertexBuffer opaqueVerts, LevelVulkanAssets assets, LevelRenderSnapshot snapshot,
        in WorldBuildContext ctx, bool hasChasmBackdrop)
    {
        const int floorRings = 56;
        var cam = ctx.Camera;
        var area = ctx.Area;
        var inMinCol = Math.Max(0, cam.PlayerCol - area.DrawRings);
        var inMaxCol = Math.Min(area.MapW - 1, cam.PlayerCol + area.DrawRings);
        var inMinRow = Math.Max(0, cam.PlayerRow - area.DrawRings);
        var inMaxRow = Math.Min(area.MapD - 1, cam.PlayerRow + area.DrawRings);
        var rowStart = cam.PlayerRow - floorRings;
        var rowEnd = cam.PlayerRow + floorRings;
        var colStart = cam.PlayerCol - floorRings;
        var colEnd = cam.PlayerCol + floorRings;
        Span<int> slotCounts = stackalloc int[12];
        var floorPlane = snapshot.ResolveFloorPlane(cam.InterpAlpha);

        for (var row = rowStart; row <= rowEnd; row++)
        {
            var inDrawRow = row >= inMinRow && row <= inMaxRow;
            EmitOutdoorFloorRow(
                opaqueVerts, assets, floorPlane, slotCounts, row, colStart, colEnd,
                inDrawRow, inMinCol, inMaxCol, area.MapW, (uint)row < (uint)area.MapD, hasChasmBackdrop);
        }

        var dominantSlot = 0;

        for (var i = 1; i < slotCounts.Length; i++)
        {
            if (slotCounts[i] > slotCounts[dominantSlot])
                dominantSlot = i;
        }

        EmitGroundSkirtBands(
            opaqueVerts, assets, colStart * 128f, (colEnd + 1) * 128f, rowStart * 128f, (rowEnd + 1) * 128f, dominantSlot + 1);
    }

    private static void EmitOutdoorFloorRow(
        GpuWorldVertexBuffer opaqueVerts, LevelVulkanAssets assets, ReadOnlySpan<ushort> floorPlane, Span<int> slotCounts,
        int row, int colStart, int colEnd, bool inDrawRow, int inMinCol, int inMaxCol, int mapW, bool inMapRow, bool hasChasmBackdrop)
    {
        var wrappedRowBase = (row & 127) << 7;
        var z0 = row * (float)LevelVoxelGrid.TileUnits;
        var runSlot = -1;
        var runStart = colStart;

        for (var col = colStart; col <= colEnd; col++)
        {
            var slot = -1;

            if (!inDrawRow || col < inMinCol || col > inMaxCol)
            {
                var floorHi = floorPlane[wrappedRowBase | (col & 127)] >> 8;
                slot = floorHi < 0x0C ? floorHi : (!hasChasmBackdrop ? 0 : -1);

                if (slot >= 0 && inMapRow && (uint)col < (uint)mapW)
                    slotCounts[slot]++;
            }

            if (slot == runSlot)
                continue;

            if (runSlot >= 0)
                EmitFloorRun(opaqueVerts, assets, runStart, col, z0, runSlot);

            runSlot = slot;
            runStart = col;
        }

        if (runSlot >= 0)
            EmitFloorRun(opaqueVerts, assets, runStart, colEnd + 1, z0, runSlot);
    }

    private static void EmitFloorRun(
        GpuWorldVertexBuffer dst, LevelVulkanAssets assets, int startCol, int endCol, float z0, int floorSlot)
    {
        var texId = assets.ResolveWorldTexId(floorSlot + 1);
        dst.AddHorizontalTile(
            startCol * 128f, endCol * 128f, z0, z0 + 128f, 0f,
            0f, (endCol - startCol) * 64f, 0f, 64f, swapUvAxes: true, texId, 0u);
    }

    private static void EmitGroundSkirtBands(
        GpuWorldVertexBuffer dst, LevelVulkanAssets assets, float bx0, float bx1, float bz0, float bz1, int rawTexId)
    {
        const float reach = 115000f;
        var texId = assets.ResolveWorldTexId(rawTexId);
        var (ox0, ox1, oz0, oz1) = (bx0 - reach, bx1 + reach, bz0 - reach, bz1 + reach);
        dst.AddHorizontalTile(ox0, ox1, oz0, bz0, 0f, 0f, (ox1 - ox0) * 0.5f, 0f, reach * 0.5f, swapUvAxes: true, texId, 0u);
        dst.AddHorizontalTile(ox0, ox1, bz1, oz1, 0f, 0f, (ox1 - ox0) * 0.5f, 0f, reach * 0.5f, swapUvAxes: true, texId, 0u);
        dst.AddHorizontalTile(ox0, bx0, bz0, bz1, 0f, 0f, reach * 0.5f, 0f, (bz1 - bz0) * 0.5f, swapUvAxes: true, texId, 0u);
        dst.AddHorizontalTile(bx1, ox1, bz0, bz1, 0f, 0f, reach * 0.5f, 0f, (bz1 - bz0) * 0.5f, swapUvAxes: true, texId, 0u);
    }
}
