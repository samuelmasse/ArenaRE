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
    /// <summary>Emits the horizontal top cap of a solid MAP1 wall when viewed from above <c>CeilH</c>.</summary>
    public void EmitSolidWallTopCap(
        GpuWorldVertexBuffer opaqueVerts, in WorldBuildContext ctx, in ModernVoxelPlanes planes, int col, int row, uint fallbackTexId)
    {
        uint capTex;
        uint capFlags = 0u;

        if (ctx.Camera.UseClassicFaceCull)
        {
            if (!planes.TryGetSolidWallCapTexId((row << 7) | col, out var classicTexId))
                return;

            capTex = assets.ResolveWorldTexId(classicTexId);
            capFlags = GpuWorldVertex.FlagFullbright;
        }
        else capTex = textures.GetTopTexture64() != null ? ctx.Surface.TopTexId : fallbackTexId;

        var x0 = col * (float)LevelVoxelGrid.TileUnits;
        var z0 = row * (float)LevelVoxelGrid.TileUnits;
        opaqueVerts.AddHorizontalTile(
            x0, x0 + 128f, z0, z0 + 128f, ctx.Area.CeilH, 0f, 64f, 0f, 64f, swapUvAxes: true, capTex, capFlags);
    }

    /// <summary>Emits a raised MAP1 block (sides + top/bottom caps) for <c>(col, row)</c>.</summary>
    public void EmitRaisedBlockCell(
        GpuWorldVertexBuffer opaqueVerts, GpuWorldVertexBuffer maskedVerts, in WorldBuildContext ctx,
        short[] corners, int col, int row, byte loByte, byte hiByte)
    {
        var voxels = content.Catalog.Tables.Domains.Media.Renderer.Voxels;
        var bottomSlot = hiByte & 0x07;
        var heightSlot = (hiByte >> 3) & 0x0F;
        var bank = !ctx.Area.IsOutdoor ? 0 : ctx.Area.IsWilderness ? 2 : 1;
        var texVOff = voxels.RaisedTexVTable[bank * 8 + bottomSlot] & 0x3F;
        var texH = voxels.RaisedTexHTable[heightSlot];
        var texStartV = (LevelRasterConstants.TextureDim - (texH + texVOff)) & 0x3F;
        var raisedBottom = grid.WallBottomTable[bottomSlot];
        var raisedTop = raisedBottom + grid.WallTopTable[heightSlot];
        var sideIds = grid.Meta.Inf?.Metadata.BoxSideTextureIds;
        var sideSlot = loByte & 0x0F;
        var rawSideTex = sideIds != null && (uint)sideSlot < (uint)sideIds.Length ? sideIds[sideSlot] : Math.Max(1, sideSlot);
        var sideTexId = assets.ResolveWorldTexId(rawSideTex);

        var wallPlane = snapshot.ResolveWallPlane(ctx.Camera.InterpAlpha);

        for (var side = 0; side < 4; side++)
        {
            StepSide(col, row, side, out var nbCol, out var nbRow);
            var nbWord = grid.InBounds(nbCol, nbRow) ? wallPlane[(nbRow << 7) | nbCol] : (ushort)0;

            if (LevelRenderMath.IsNeighborOccluding(nbWord))
                continue;

            if (!LevelVulkanWorldGeometry.TryResolveWallSegment(
                    corners, col, row, 0, side, side, out var x0, out var z0, out var x1, out var z1))
                continue;

            var normal = LevelVulkanWorldGeometry.GetCardinalNormal(side);

            if (LevelVulkanWorldGeometry.IsCardinalFaceCulled(in ctx, x0, z0, x1, z1, side, normal))
                continue;

            maskedVerts.AddVerticalQuad(
                x0, z0, x1, z1, raisedBottom, raisedTop, 0f, 64f, texStartV, texStartV + texH,
                normal, sideTexId, GpuWorldVertex.FlagTransparentZero);
        }

        EmitRaisedBlockCaps(opaqueVerts, in ctx, col, row, (loByte >> 4) & 0x0F, raisedBottom, raisedTop);
    }

    /// <summary>Emits a special MAP1 fence, edge barrier, animated door, or diagonal wall for <c>(col, row)</c>.</summary>
    public void EmitSpecialMap1Cell(
        GpuWorldVertexBuffer opaqueVerts, GpuWorldVertexBuffer maskedVerts, in WorldBuildContext ctx,
        short[] corners, int col, int row, int cellIdx, ushort wallWord, byte loByte, byte hiByte)
    {
        var texId = assets.ResolveWorldTexId(loByte & 0x3F);

        switch (wallWord >> 12)
        {
            case 0x9:
                EmitFenceCell(maskedVerts, in ctx, corners, col, row, wallWord, texId);
                break;
            case 0xA:
                EmitEdgeBarrierCell(maskedVerts, in ctx, corners, col, row, loByte, hiByte, texId);
                break;
            case 0xB:
                EmitDoorCell(maskedVerts, in ctx, corners, col, row, cellIdx, loByte, hiByte, texId);
                break;
            case 0xD:
                EmitDiagonalCell(opaqueVerts, in ctx, corners, col, row, hiByte, texId);
                break;
        }
    }

    /// <summary>Emits multi-story MAP2 upper outdoor wall tiers and top roof cap for <c>(col, row)</c>.</summary>
    public void EmitUpperMap2Cell(GpuWorldVertexBuffer opaqueVerts, in WorldBuildContext ctx, int col, int row, ushort curWord)
    {
        var curTier = LevelRenderMath.UnpackUpperWallTier(curWord);
        var texId = assets.ResolveWorldTexId(curWord & 0x3F);
        var corners = content.Catalog.Tables.Domains.Media.Renderer.Voxels.WallCornerTable;
        var highestTop = (curTier + 2) * LevelRenderConstants.UpperTierHeight;
        var ceilingPlane = snapshot.ResolveCeilingPlane(ctx.Camera.InterpAlpha);

        for (var side = 0; side < 4; side++)
            EmitUpperMap2Side(opaqueVerts, in ctx, ceilingPlane, corners, col, row, curTier, side, texId);

        if (ctx.Camera.EyeUp > highestTop)
        {
            var xMin = col * (float)LevelVoxelGrid.TileUnits;
            var zMin = row * (float)LevelVoxelGrid.TileUnits;
            var roofTex = textures.GetTopTexture64() != null ? ctx.Surface.TopTexId : texId;
            opaqueVerts.AddHorizontalTile(
                xMin, xMin + 128f, zMin, zMin + 128f, highestTop, 0f, 64f, 0f, 64f, swapUvAxes: false, roofTex, 0u);
        }
    }

    private void EmitEdgeBarrierCell(
        GpuWorldVertexBuffer maskedVerts, in WorldBuildContext ctx, short[] corners,
        int col, int row, byte loByte, byte hiByte, uint texId)
    {
        var wallPlane = snapshot.ResolveWallPlane(ctx.Camera.InterpAlpha);
        var nsSide = row >= ctx.Camera.PlayerRow ? 0 : 2;
        var nsRow = row >= ctx.Camera.PlayerRow ? row - 1 : row + 1;
        var ewSide = col >= ctx.Camera.PlayerCol ? 3 : 1;
        var ewCol = col >= ctx.Camera.PlayerCol ? col - 1 : col + 1;
        var nsWord = grid.InBounds(col, nsRow) ? wallPlane[(nsRow << 7) | col] : (ushort)0;
        var ewWord = grid.InBounds(ewCol, row) ? wallPlane[(row << 7) | ewCol] : (ushort)0;
        int originalSide;

        if (!LevelRenderMath.IsNeighborOccluding(nsWord))
            originalSide = nsSide;
        else if (!LevelRenderMath.IsNeighborOccluding(ewWord))
            originalSide = ewSide;
        else return;

        var edgeSide = (loByte >> 6) & 0x03;
        var shift = ((hiByte & 0x0F) >> 1) << 3;

        if (ctx.Area.IsOutdoor)
            shift = (shift << 2) - 8;

        if (LevelVulkanWorldGeometry.TryResolveWallSegment(
                corners, col, row, 4, edgeSide, originalSide, out var x0, out var z0, out var x1, out var z1))
        {
            maskedVerts.AddVerticalQuad(
                x0, z0, x1, z1, shift, ctx.Area.CeilH + shift, 0f, 64f, 0f, 64f,
                Vec2.Zero, texId, GpuWorldVertex.FlagTransparentZero);
        }
    }

    private void EmitDiagonalCell(
        GpuWorldVertexBuffer opaqueVerts, in WorldBuildContext ctx, short[] corners,
        int col, int row, byte hiByte, uint texId)
    {
        var wallPlane = snapshot.ResolveWallPlane(ctx.Camera.InterpAlpha);
        var nsRow = row >= ctx.Camera.PlayerRow ? row - 1 : row + 1;
        var ewCol = col >= ctx.Camera.PlayerCol ? col - 1 : col + 1;
        var nsWord = grid.InBounds(col, nsRow) ? wallPlane[(nsRow << 7) | col] : (ushort)0;
        var ewWord = grid.InBounds(ewCol, row) ? wallPlane[(row << 7) | ewCol] : (ushort)0;

        if (LevelRenderMath.IsNeighborOccluding(nsWord) && LevelRenderMath.IsNeighborOccluding(ewWord))
            return;

        var diagSide = (hiByte & 0x01) != 0 ? 2 : 0;

        if (LevelVulkanWorldGeometry.TryResolveWallSegment(
                corners, col, row, 8, diagSide, diagSide, out var x0, out var z0, out var x1, out var z1))
            opaqueVerts.AddVerticalQuad(x0, z0, x1, z1, 0f, ctx.Area.CeilH, 0f, 64f, 0f, 64f, Vec2.Zero, texId, 0u);
    }

    private void EmitUpperMap2Side(
        GpuWorldVertexBuffer opaqueVerts, in WorldBuildContext ctx, ReadOnlySpan<ushort> ceilingPlane,
        short[] corners, int col, int row, int curTier, int side, uint texId)
    {
        StepSide(col, row, side, out var nbCol, out var nbRow);
        var nbWord = grid.InBounds(nbCol, nbRow) ? ceilingPlane[(nbRow << 7) | nbCol] : (ushort)0;
        var baseTiers = 0;
        var extraTiers = curTier;

        if (nbWord != 0)
        {
            var nbTier = LevelRenderMath.UnpackUpperWallTier(nbWord);

            if (nbTier >= curTier)
                return;

            baseTiers = nbTier + 1;
            extraTiers = curTier - nbTier - 1;
        }

        if (!LevelVulkanWorldGeometry.TryResolveWallSegment(
                corners, col, row, 0, side, side, out var x0, out var z0, out var x1, out var z1))
            return;

        var normal = LevelVulkanWorldGeometry.GetCardinalNormal(side);

        if (LevelVulkanWorldGeometry.IsCardinalFaceCulled(in ctx, x0, z0, x1, z1, side, normal))
            return;

        var repeatCount = extraTiers + 1;
        var botUp = (baseTiers + 1) * LevelRenderConstants.UpperTierHeight;
        var topUp = botUp + repeatCount * LevelRenderConstants.UpperTierHeight;
        opaqueVerts.AddVerticalQuad(
            x0, z0, x1, z1, botUp, topUp, 0f, 64f, 0f, repeatCount * 64f, normal, texId, 0u);
    }

    private void EmitRaisedBlockCaps(
        GpuWorldVertexBuffer opaqueVerts, in WorldBuildContext ctx, int col, int row,
        int capSlot, int raisedBottom, int raisedTop)
    {
        var capIds = grid.Meta.Inf?.Metadata.BoxCapTextureIds;
        var rawCapTex = capIds != null && (uint)capSlot < (uint)capIds.Length && capIds[capSlot] > 0
            ? capIds[capSlot]
            : (grid.Meta.Inf?.Metadata.TopTextureId ?? 1);
        var capTexId = assets.ResolveWorldTexId(rawCapTex > 0 ? rawCapTex : 1);
        var x0 = col * (float)LevelVoxelGrid.TileUnits;
        var z0 = row * (float)LevelVoxelGrid.TileUnits;

        if (ctx.Camera.EyeUp > raisedTop)
        {
            opaqueVerts.AddHorizontalTile(
                x0, x0 + 128f, z0, z0 + 128f, raisedTop, 0f, 64f, 0f, 64f, swapUvAxes: true, capTexId, GpuWorldVertex.FlagFullbright);
        }

        if (ctx.Camera.EyeUp < raisedBottom)
        {
            opaqueVerts.AddHorizontalTile(
                x0, x0 + 128f, z0, z0 + 128f, raisedBottom + 2, 0f, 64f, 0f, 64f,
                swapUvAxes: true, capTexId, GpuWorldVertex.FlagFullbright);
        }
    }

    private void EmitFenceCell(
        GpuWorldVertexBuffer maskedVerts, in WorldBuildContext ctx, short[] corners,
        int col, int row, ushort wallWord, uint texId)
    {
        var wallPlane = snapshot.ResolveWallPlane(ctx.Camera.InterpAlpha);

        for (var side = 0; side < 4; side++)
        {
            StepSide(col, row, side, out var nbCol, out var nbRow);
            var nbWord = grid.InBounds(nbCol, nbRow) ? wallPlane[(nbRow << 7) | nbCol] : (ushort)0;

            if (LevelRenderMath.IsNeighborOccluding(nbWord) || (ctx.Area.IsWilderness && wallWord == nbWord))
                continue;

            if (!LevelVulkanWorldGeometry.TryResolveWallSegment(
                    corners, col, row, 0, side, side, out var x0, out var z0, out var x1, out var z1))
                continue;

            var normal = LevelVulkanWorldGeometry.GetCardinalNormal(side);

            if (LevelVulkanWorldGeometry.IsCardinalFaceCulled(in ctx, x0, z0, x1, z1, side, normal))
                continue;

            maskedVerts.AddVerticalQuad(
                x0, z0, x1, z1, 0f, ctx.Area.CeilH, 0f, 64f, 0f, 64f, normal, texId, GpuWorldVertex.FlagTransparentZero);
        }
    }

    private void EmitDoorCell(
        GpuWorldVertexBuffer maskedVerts, in WorldBuildContext ctx, short[] corners,
        int col, int row, int cellIdx, byte loByte, byte hiByte, uint texId)
    {
        var doorStyle = (loByte >> 6) & 0x03;
        var curProgress = (hiByte >> 1) & 0x07;
        var progress = snapshot.LerpDoorProgress(cellIdx, curProgress, ctx.Camera.InterpAlpha);
        var nsSide = row >= ctx.Camera.PlayerRow ? 0 : 2;
        var ewSide = col >= ctx.Camera.PlayerCol ? 3 : 1;

        var wallPlane = snapshot.ResolveWallPlane(ctx.Camera.InterpAlpha);
        TryEmitDoorSide(maskedVerts, in ctx, wallPlane, corners, col, row, nsSide, doorStyle, progress, texId);
        TryEmitDoorSide(maskedVerts, in ctx, wallPlane, corners, col, row, ewSide, doorStyle, progress, texId);
    }

    private void TryEmitDoorSide(
        GpuWorldVertexBuffer maskedVerts, in WorldBuildContext ctx, ReadOnlySpan<ushort> wallPlane,
        short[] corners, int col, int row, int side, int doorStyle, float progress, uint texId)
    {
        StepSide(col, row, side, out var nbCol, out var nbRow);
        var nbWord = grid.InBounds(nbCol, nbRow) ? wallPlane[(nbRow << 7) | nbCol] : (ushort)0;

        if (LevelRenderMath.IsNeighborOccluding(nbWord))
            return;

        if (!LevelVulkanWorldGeometry.TryResolveWallSegment(
                corners, col, row, 0, side, side, out var x0, out var z0, out var x1, out var z1))
            return;

        var normal = LevelVulkanWorldGeometry.GetCardinalNormal(side);

        if (progress <= 0.01f && LevelVulkanWorldGeometry.IsCardinalFaceCulled(in ctx, x0, z0, x1, z1, side, normal))
            return;

        var doorNormal = progress > 0.01f ? Vec2.Zero : normal;
        LevelVulkanWorldGeometry.EmitAnimatedDoor(maskedVerts, x0, z0, x1, z1, ctx.Area.CeilH, doorStyle, progress, doorNormal, texId);
    }

    private static void StepSide(int col, int row, int side, out int nbCol, out int nbRow)
    {
        nbCol = side switch { 1 => col + 1, 3 => col - 1, _ => col };
        nbRow = side switch { 0 => row - 1, 2 => row + 1, _ => row };
    }
}
