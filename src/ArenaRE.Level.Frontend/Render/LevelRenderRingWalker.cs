namespace ArenaRE;

/// <summary>Walks visible map squares in back-to-front concentric rings and dispatches wall, flat, and Ent drawing.</summary>
[Level]
public class LevelRenderRingWalker(
    LevelVoxelGrid grid,
    LevelRenderState state,
    LevelRenderConfigState config,
    LevelRenderCellBucketer bucketer,
    LevelRenderWallPass walls,
    LevelRenderFlatSprites flatSprites,
    LevelRenderActorSprites actorSprites)
{
    /// <summary>Traverses concentric map rings around the camera for either the chasm pass or wall/sprite pass.</summary>
    public void WalkConcentricRings(ClassicFramebuffer framebuffer, bool wallPass)
    {
        if (wallPass)
            bucketer.BucketStaleCarryoverActors(actorSprites.GetFrameZeroStaleActors());

        var detailRings = config.Options.DetailRings;
        var reach = state.Frame.Pose.EyeHeight < 0
            ? (wallPass ? Math.Max(1, detailRings >> 1) : detailRings << 1)
            : (wallPass ? detailRings : detailRings << 1);
        var lastCol = int.MinValue;
        var lastRow = int.MinValue;

        for (var ring = reach; ring >= 1; ring--)
        {
            for (var step = 0; step <= ring; step++)
                VisitSymmetricRingOctants(framebuffer, ring, step, wallPass, ref lastCol, ref lastRow);
        }

        VisitSquareStep(framebuffer, 0, 0, wallPass, ref lastCol, ref lastRow);
    }

    private void VisitSymmetricRingOctants(
        ClassicFramebuffer framebuffer,
        int ring,
        int step,
        bool wallPass,
        ref int lastCol,
        ref int lastRow)
    {
        var relCol = -ring + step;
        var relRow = -ring;
        VisitSquareStep(framebuffer, relCol, relRow, wallPass, ref lastCol, ref lastRow);
        relCol = -relCol;
        VisitSquareStep(framebuffer, relCol, relRow, wallPass, ref lastCol, ref lastRow);
        relRow = -relRow;

        if (relRow != 0)
        {
            VisitSquareStep(framebuffer, relCol, relRow, wallPass, ref lastCol, ref lastRow);
            relCol = -relCol;
            VisitSquareStep(framebuffer, relCol, relRow, wallPass, ref lastCol, ref lastRow);
            relRow = -relRow;
        }
        else
        {
            relCol = -relCol;
            relRow = -relRow;
        }

        if (relCol != relRow)
        {
            (relCol, relRow) = (relRow, relCol);
            VisitSquareStep(framebuffer, relCol, relRow, wallPass, ref lastCol, ref lastRow);
            relCol = -relCol;
            VisitSquareStep(framebuffer, relCol, relRow, wallPass, ref lastCol, ref lastRow);
            relRow = -relRow;

            if (relRow != 0)
            {
                VisitSquareStep(framebuffer, relCol, relRow, wallPass, ref lastCol, ref lastRow);
                relCol = -relCol;
                VisitSquareStep(framebuffer, relCol, relRow, wallPass, ref lastCol, ref lastRow);
            }
        }
    }

    private void VisitSquareStep(
        ClassicFramebuffer framebuffer,
        int relCol,
        int relRow,
        bool wallPass,
        ref int lastCol,
        ref int lastRow)
    {
        var col = state.Frame.Pose.PlayerCol + relCol;
        var row = state.Frame.Pose.PlayerRow + relRow;

        if ((uint)col >= (uint)state.Frame.World.MapWidth || (uint)row >= (uint)state.Frame.World.MapDepth)
            return;

        if (col == lastCol && row == lastRow)
            return;

        lastCol = col;
        lastRow = row;

        if (config.Options.OnActivateFlatCreature != null)
            TryActivateMarkedCreatureFlat(col, row);

        RenderVisibleSquare(framebuffer, col, row, wallPass);
    }

    private void RenderVisibleSquare(ClassicFramebuffer framebuffer, int col, int row, bool wallPass)
    {
        var cellIdx = (row << 7) | col;
        var floorWord = grid.FloorPlane[cellIdx];
        var floorHi = floorWord >> 8;

        if (floorHi >= 0x0C)
        {
            if (floorHi == 0x0C)
                state.TexCache.FloorAnimState = 0;
            else if (!state.Frame.World.IsOutdoor && floorHi != 0x0D)
                state.TexCache.FloorAnimState = 2;
            else state.TexCache.FloorAnimState = 1;
        }

        if (!wallPass)
        {
            walls.DrawChasmSides(framebuffer, col, row, cellIdx, floorWord);
            DrawCellEnts(framebuffer, col, row, cellIdx, false);
            return;
        }

        walls.DrawSquareFacesMap1(framebuffer, col, row, cellIdx);

        if (state.Frame.World.IsOutdoor)
            walls.DrawSquareFacesUpperMap2(framebuffer, col, row, cellIdx);

        var floorFlatLow = floorWord & 0xFF;

        if (floorFlatLow != 0 && !state.Buckets.CellHasFlatEnt[cellIdx])
            flatSprites.DrawPerchedFloorFlat(framebuffer, col, row, cellIdx, floorFlatLow);

        var wallWord = grid.WallPlane[cellIdx];

        if ((wallWord >> 12) == 0x8
            && (wallWord & 0x0200) == 0
            && !state.Buckets.CellHasFlatEnt[cellIdx]
            && !flatSprites.IsWallFlatOccludedByNeighbors(col, row))
            flatSprites.DrawMapFlatSprite(framebuffer, col, row, wallWord & 0xFF, 0, true, -1, SpriteScalerStackSlot.WallPlaneFlat);

        DrawCellEnts(framebuffer, col, row, cellIdx, true);
    }

    private void DrawCellEnts(ClassicFramebuffer framebuffer, int col, int row, int cellIdx, bool wallPass)
    {
        var count = bucketer.CollectSortedCellNodes(cellIdx);

        if (count <= 0)
            return;

        var scratch = state.Buckets.CellSortScratch;

        for (var i = 0; i < count; i++)
        {
            var node = scratch[i];

            switch (node.Kind)
            {
                case CellEntKind.StaticFlat:
                    flatSprites.DrawStaticFlatEnt(framebuffer, col, row, cellIdx, node.BagIndex, bucketer.GetFlat(node.BagIndex), wallPass);
                    break;
                case CellEntKind.Actor when wallPass:
                    actorSprites.DrawActorEnt(framebuffer, node.BagIndex, bucketer.GetActor(node.BagIndex));
                    break;
                case CellEntKind.StaleCarryoverActor when wallPass:
                    actorSprites.DrawStaleCarryoverActor(framebuffer, node.BagIndex);
                    break;
                case CellEntKind.ProjectilePreLaunch when wallPass:
                    flatSprites.DrawProjectileEnt(framebuffer, bucketer.GetProjectile(node.BagIndex), true);
                    break;
                case CellEntKind.Projectile when wallPass:
                    flatSprites.DrawProjectileEnt(framebuffer, bucketer.GetProjectile(node.BagIndex), false);
                    break;
                case CellEntKind.LootPile when wallPass:
                    flatSprites.DrawLootEnt(framebuffer, node.BagIndex, bucketer.GetLoot(node.BagIndex));
                    break;
            }
        }
    }

    private void TryActivateMarkedCreatureFlat(int col, int row)
    {
        var wallWord = grid.WallPlane[(row << 7) | col];

        if ((wallWord >> 12) != 0x8 || (wallWord & 0x0200) == 0)
            return;

        var nsRow = row >= state.Frame.Pose.PlayerRow ? row - 1 : row + 1;
        var ewCol = col >= state.Frame.Pose.PlayerCol ? col - 1 : col + 1;

        if (flatSprites.IsOpaqueWallNeighbor(col, nsRow) && flatSprites.IsOpaqueWallNeighbor(ewCol, row))
            return;

        var inf = grid.Meta.Inf;
        var callback = config.Options.OnActivateFlatCreature;

        if (inf == null || callback == null)
            return;

        var flatId = (byte)(wallWord & 0xFF);

        for (var itemId = 32; itemId < 32 + 50; itemId++)
        {
            if (inf.ItemFlats.TryGetValue(itemId, out var mappedFlat) && mappedFlat == flatId)
            {
                callback((col << 7) + 64, (row << 7) + 64, flatId, itemId - 32 + 1);
                return;
            }
        }
    }
}
