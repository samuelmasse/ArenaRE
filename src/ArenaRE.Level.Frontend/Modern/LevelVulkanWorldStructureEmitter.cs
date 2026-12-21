namespace ArenaRE;

/// <summary>Emits raised blocks, fences, edge barriers, animated doors, diagonals, and MAP2 multi-story tiers.</summary>
[Level]
public class LevelVulkanWorldStructureEmitter(
    AppArenaContent content,
    LevelVoxelGrid grid,
    LevelTextureBank textures,
    LevelVulkanAssets assets,
    LevelRenderSnapshot snapshot)
{
    /// <summary>Emits a raised MAP1 block (sides + top/bottom caps) for <c>(col, row)</c>.</summary>
    public void EmitRaisedBlockCell(
        GpuWorldVertexBuffer opaqueVerts,
        GpuWorldVertexBuffer maskedVerts,
        in WorldBuildContext ctx,
        short[] corners,
        int col,
        int row,
        byte loByte,
        byte hiByte)
    {
        var voxels = content.Catalog.Tables.Domains.Media.Renderer.Voxels;
        var bottomSlot = hiByte & 0x07;
        var heightSlot = (hiByte >> 3) & 0x0F;
        var bank = !ctx.IsOutdoor ? 0 : ctx.IsWilderness ? 2 : 1;
        var texVOff = voxels.RaisedTexVTable[bank * 8 + bottomSlot] & 0x3F;
        var texH = voxels.RaisedTexHTable[heightSlot];
        var texStartV = (LevelRasterConstants.TextureDim - (texH + texVOff)) & 0x3F;
        var raisedBottom = grid.WallBottomTable[bottomSlot];
        var raisedTop = raisedBottom + grid.WallTopTable[heightSlot];
        var sideIds = grid.Meta.Inf?.Metadata.BoxSideTextureIds;
        var sideSlot = loByte & 0x0F;
        var rawSideTex = sideIds != null && (uint)sideSlot < (uint)sideIds.Length ? sideIds[sideSlot] : Math.Max(1, sideSlot);
        var sideTexId = assets.ResolveWorldTexId(rawSideTex);

        for (var side = 0; side < 4; side++)
        {
            StepSide(col, row, side, out var nbCol, out var nbRow);
            var nbWord = grid.InBounds(nbCol, nbRow) ? grid.WallPlane[(nbRow << 7) | nbCol] : (ushort)0;

            if (LevelRenderMath.IsNeighborOccluding(nbWord))
                continue;

            if (!LevelVulkanWorldGeometry.TryResolveWallSegment(
                    corners, col, row, 0, side, side, out var x0, out var z0, out var x1, out var z1))
                continue;

            maskedVerts.AddVerticalQuad(
                x0, z0, x1, z1, raisedBottom, raisedTop, 0f, 64f, texStartV, texStartV + texH,
                LevelVulkanWorldGeometry.GetCardinalNormal(side), sideTexId, GpuWorldVertex.FlagTransparentZero);
        }

        EmitRaisedBlockCaps(opaqueVerts, in ctx, col, row, (loByte >> 4) & 0x0F, raisedBottom, raisedTop);
    }

    /// <summary>Emits a special MAP1 fence, edge barrier, animated door, or diagonal wall for <c>(col, row)</c>.</summary>
    public void EmitSpecialMap1Cell(
        GpuWorldVertexBuffer opaqueVerts,
        GpuWorldVertexBuffer maskedVerts,
        in WorldBuildContext ctx,
        short[] corners,
        int col,
        int row,
        int cellIdx,
        ushort wallWord,
        byte loByte,
        byte hiByte)
    {
        var kind = wallWord >> 12;
        var texId = assets.ResolveWorldTexId(loByte & 0x3F);

        if (kind == 0x9)
        {
            EmitFenceCell(maskedVerts, in ctx, corners, col, row, wallWord, texId);
            return;
        }

        if (kind == 0xA)
        {
            var edgeSide = (loByte >> 6) & 0x03;
            var shift = ((hiByte & 0x0F) >> 1) << 3;

            if (ctx.IsOutdoor)
                shift = (shift << 2) - 8;

            if (LevelVulkanWorldGeometry.TryResolveWallSegment(
                    corners, col, row, 4, edgeSide, edgeSide, out var x0, out var z0, out var x1, out var z1))
            {
                maskedVerts.AddVerticalQuad(
                    x0, z0, x1, z1, shift, ctx.CeilH + shift, 0f, 64f, 0f, 64f, Vec2.Zero, texId, GpuWorldVertex.FlagTransparentZero);
            }

            return;
        }

        if (kind == 0xB)
        {
            EmitDoorCell(maskedVerts, in ctx, corners, col, row, cellIdx, loByte, hiByte, texId);
            return;
        }

        if (kind == 0xD)
        {
            var diagSide = (hiByte & 0x01) != 0 ? 2 : 0;

            if (LevelVulkanWorldGeometry.TryResolveWallSegment(
                    corners, col, row, 8, diagSide, diagSide, out var x0, out var z0, out var x1, out var z1))
                opaqueVerts.AddVerticalQuad(x0, z0, x1, z1, 0f, ctx.CeilH, 0f, 64f, 0f, 64f, Vec2.Zero, texId, 0u);
        }
    }

    /// <summary>Emits multi-story MAP2 upper outdoor wall tiers and top roof cap for <c>(col, row)</c>.</summary>
    public void EmitUpperMap2Cell(GpuWorldVertexBuffer opaqueVerts, in WorldBuildContext ctx, int col, int row, ushort curWord)
    {
        var curTier = LevelRenderMath.UnpackUpperWallTier(curWord);
        var texId = assets.ResolveWorldTexId(curWord & 0x3F);
        var corners = content.Catalog.Tables.Domains.Media.Renderer.Voxels.WallCornerTable;
        var highestTop = (curTier + 2) * LevelRenderConstants.UpperTierHeight;

        for (var side = 0; side < 4; side++)
        {
            StepSide(col, row, side, out var nbCol, out var nbRow);
            var nbWord = grid.InBounds(nbCol, nbRow) ? grid.CeilingPlane[(nbRow << 7) | nbCol] : (ushort)0;
            var baseTiers = 0;
            var extraTiers = curTier;

            if (nbWord != 0)
            {
                var nbTier = LevelRenderMath.UnpackUpperWallTier(nbWord);

                if (nbTier >= curTier)
                    continue;

                baseTiers = nbTier + 1;
                extraTiers = curTier - nbTier - 1;
            }

            if (!LevelVulkanWorldGeometry.TryResolveWallSegment(
                    corners, col, row, 0, side, side, out var x0, out var z0, out var x1, out var z1))
                continue;

            var repeatCount = extraTiers + 1;
            var botUp = (baseTiers + 1) * LevelRenderConstants.UpperTierHeight;
            var topUp = botUp + repeatCount * LevelRenderConstants.UpperTierHeight;
            opaqueVerts.AddVerticalQuad(
                x0, z0, x1, z1, botUp, topUp, 0f, 64f, 0f, repeatCount * 64f, LevelVulkanWorldGeometry.GetCardinalNormal(side), texId, 0u);
        }

        var xMin = col * (float)LevelVoxelGrid.TileUnits;
        var zMin = row * (float)LevelVoxelGrid.TileUnits;
        var roofTex = textures.GetTopTexture64() != null ? ctx.TopTexId : texId;
        opaqueVerts.AddHorizontalTile(xMin, xMin + 128f, zMin, zMin + 128f, highestTop, 0f, 64f, 0f, 64f, swapUvAxes: false, roofTex, 0u);
    }

    private void EmitRaisedBlockCaps(
        GpuWorldVertexBuffer opaqueVerts,
        in WorldBuildContext ctx,
        int col,
        int row,
        int capSlot,
        int raisedBottom,
        int raisedTop)
    {
        var capIds = grid.Meta.Inf?.Metadata.BoxCapTextureIds;
        var rawCapTex = capIds != null && (uint)capSlot < (uint)capIds.Length && capIds[capSlot] > 0
            ? capIds[capSlot]
            : (grid.Meta.Inf?.Metadata.TopTextureId ?? 1);
        var capTexId = assets.ResolveWorldTexId(rawCapTex > 0 ? rawCapTex : 1);
        var x0 = col * (float)LevelVoxelGrid.TileUnits;
        var z0 = row * (float)LevelVoxelGrid.TileUnits;

        if (ctx.EyeUp > raisedTop)
        {
            opaqueVerts.AddHorizontalTile(
                x0, x0 + 128f, z0, z0 + 128f, raisedTop, 0f, 64f, 0f, 64f, swapUvAxes: true, capTexId, GpuWorldVertex.FlagFullbright);
        }

        if (ctx.EyeUp < raisedBottom)
        {
            opaqueVerts.AddHorizontalTile(
                x0, x0 + 128f, z0, z0 + 128f, raisedBottom + 2, 0f, 64f, 0f, 64f,
                swapUvAxes: true, capTexId, GpuWorldVertex.FlagFullbright);
        }
    }

    private void EmitFenceCell(
        GpuWorldVertexBuffer maskedVerts,
        in WorldBuildContext ctx,
        short[] corners,
        int col,
        int row,
        ushort wallWord,
        uint texId)
    {
        for (var side = 0; side < 4; side++)
        {
            StepSide(col, row, side, out var nbCol, out var nbRow);
            var nbWord = grid.InBounds(nbCol, nbRow) ? grid.WallPlane[(nbRow << 7) | nbCol] : (ushort)0;

            if (LevelRenderMath.IsNeighborOccluding(nbWord) || (ctx.IsWilderness && wallWord == nbWord))
                continue;

            if (!LevelVulkanWorldGeometry.TryResolveWallSegment(
                    corners, col, row, 0, side, side, out var x0, out var z0, out var x1, out var z1))
                continue;

            maskedVerts.AddVerticalQuad(
                x0, z0, x1, z1, 0f, ctx.CeilH, 0f, 64f, 0f, 64f,
                LevelVulkanWorldGeometry.GetCardinalNormal(side), texId, GpuWorldVertex.FlagTransparentZero);
        }
    }

    private void EmitDoorCell(
        GpuWorldVertexBuffer maskedVerts,
        in WorldBuildContext ctx,
        short[] corners,
        int col,
        int row,
        int cellIdx,
        byte loByte,
        byte hiByte,
        uint texId)
    {
        var doorStyle = (loByte >> 6) & 0x03;
        var curProgress = (hiByte >> 1) & 0x07;
        var progress = snapshot.LerpDoorProgress(cellIdx, curProgress, ctx.InterpAlpha);
        var nsSide = row >= ctx.PlayerRow ? 0 : 2;
        var ewSide = col >= ctx.PlayerCol ? 3 : 1;

        TryEmitDoorSide(maskedVerts, corners, col, row, nsSide, ctx.CeilH, doorStyle, progress, texId);
        TryEmitDoorSide(maskedVerts, corners, col, row, ewSide, ctx.CeilH, doorStyle, progress, texId);
    }

    private void TryEmitDoorSide(
        GpuWorldVertexBuffer maskedVerts,
        short[] corners,
        int col,
        int row,
        int side,
        float ceilH,
        int doorStyle,
        float progress,
        uint texId)
    {
        StepSide(col, row, side, out var nbCol, out var nbRow);
        var nbWord = grid.InBounds(nbCol, nbRow) ? grid.WallPlane[(nbRow << 7) | nbCol] : (ushort)0;

        if (LevelRenderMath.IsNeighborOccluding(nbWord))
            return;

        if (!LevelVulkanWorldGeometry.TryResolveWallSegment(
                corners, col, row, 0, side, side, out var x0, out var z0, out var x1, out var z1))
            return;

        LevelVulkanWorldGeometry.EmitAnimatedDoor(
            maskedVerts, x0, z0, x1, z1, ceilH, doorStyle, progress, LevelVulkanWorldGeometry.GetCardinalNormal(side), texId);
    }

    /// <summary>Emits wrapped outdoor floor tiles beyond the active draw rings and a continuous horizon ground skirt.</summary>
    public void EmitOutdoorHorizonGround(GpuWorldVertexBuffer opaqueVerts, in WorldBuildContext ctx, bool hasChasmBackdrop)
    {
        const int floorRings = 56;
        var inMinCol = Math.Max(0, ctx.PlayerCol - ctx.DrawRings);
        var inMaxCol = Math.Min(ctx.MapW - 1, ctx.PlayerCol + ctx.DrawRings);
        var inMinRow = Math.Max(0, ctx.PlayerRow - ctx.DrawRings);
        var inMaxRow = Math.Min(ctx.MapD - 1, ctx.PlayerRow + ctx.DrawRings);
        var rowStart = ctx.PlayerRow - floorRings;
        var rowEnd = ctx.PlayerRow + floorRings;
        var colStart = ctx.PlayerCol - floorRings;
        var colEnd = ctx.PlayerCol + floorRings;
        Span<int> slotCounts = stackalloc int[12];

        for (var row = rowStart; row <= rowEnd; row++)
        {
            var inDrawRow = row >= inMinRow && row <= inMaxRow;
            var inMapRow = (uint)row < (uint)ctx.MapD;
            var wrappedRowBase = (row & 127) << 7;
            var z0 = row * (float)LevelVoxelGrid.TileUnits;
            var runSlot = -1;
            var runStart = colStart;

            for (var col = colStart; col <= colEnd; col++)
            {
                var slot = -1;

                if (!inDrawRow || col < inMinCol || col > inMaxCol)
                {
                    var floorHi = grid.FloorPlane[wrappedRowBase | (col & 127)] >> 8;
                    slot = floorHi < 0x0C ? floorHi : (!hasChasmBackdrop ? 0 : -1);

                    if (slot >= 0 && inMapRow && (uint)col < (uint)ctx.MapW)
                        slotCounts[slot]++;
                }

                if (slot == runSlot)
                    continue;

                if (runSlot >= 0)
                    EmitFloorRun(opaqueVerts, runStart, col, z0, runSlot);

                runSlot = slot;
                runStart = col;
            }

            if (runSlot >= 0)
                EmitFloorRun(opaqueVerts, runStart, colEnd + 1, z0, runSlot);
        }

        var dominantSlot = 0;

        for (var i = 1; i < slotCounts.Length; i++)
        {
            if (slotCounts[i] > slotCounts[dominantSlot])
                dominantSlot = i;
        }

        EmitGroundSkirtBands(
            opaqueVerts, colStart * 128f, (colEnd + 1) * 128f, rowStart * 128f, (rowEnd + 1) * 128f, dominantSlot + 1);
    }

    private void EmitFloorRun(GpuWorldVertexBuffer dst, int startCol, int endCol, float z0, int floorSlot)
    {
        var texId = assets.ResolveWorldTexId(floorSlot + 1);
        dst.AddHorizontalTile(
            startCol * 128f, endCol * 128f, z0, z0 + 128f, 0f, 0f, (endCol - startCol) * 64f, 0f, 64f, swapUvAxes: true, texId, 0u);
    }

    private void EmitGroundSkirtBands(GpuWorldVertexBuffer dst, float bx0, float bx1, float bz0, float bz1, int rawTexId)
    {
        const float reach = 115000f;
        var texId = assets.ResolveWorldTexId(rawTexId);
        var (ox0, ox1, oz0, oz1) = (bx0 - reach, bx1 + reach, bz0 - reach, bz1 + reach);
        dst.AddHorizontalTile(ox0, ox1, oz0, bz0, 0f, 0f, (ox1 - ox0) * 0.5f, 0f, reach * 0.5f, swapUvAxes: true, texId, 0u);
        dst.AddHorizontalTile(ox0, ox1, bz1, oz1, 0f, 0f, (ox1 - ox0) * 0.5f, 0f, reach * 0.5f, swapUvAxes: true, texId, 0u);
        dst.AddHorizontalTile(ox0, bx0, bz0, bz1, 0f, 0f, reach * 0.5f, 0f, (bz1 - bz0) * 0.5f, swapUvAxes: true, texId, 0u);
        dst.AddHorizontalTile(bx1, ox1, bz0, bz1, 0f, 0f, reach * 0.5f, 0f, (bz1 - bz0) * 0.5f, swapUvAxes: true, texId, 0u);
    }

    private static void StepSide(int col, int row, int side, out int nbCol, out int nbRow)
    {
        nbCol = side switch { 1 => col + 1, 3 => col - 1, _ => col };
        nbRow = side switch { 0 => row - 1, 2 => row + 1, _ => row };
    }
}
