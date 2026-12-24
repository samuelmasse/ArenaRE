namespace ArenaRE;

/// <summary>Buckets live level Ents into 128x128 spatial cell chains and sorts each cell into classic draw order.</summary>
[Level]
public class LevelRenderCellBucketer(
    LevelVoxelGrid grid,
    LevelFlatBag flats,
    LevelActorBag actors,
    LevelProjectileBag projectiles,
    LevelLootBag lootPiles,
    LevelRenderState state)
{
    /// <summary>Gets a flat Ent by bag index.</summary>
    public EntMutIdx GetFlat(int bagIndex) => flats.Ents[bagIndex];

    /// <summary>Gets an actor Ent by bag index.</summary>
    public EntMutIdx GetActor(int bagIndex) => actors.Ents[bagIndex];

    /// <summary>Gets a projectile Ent by bag index.</summary>
    public EntMutIdx GetProjectile(int bagIndex) => projectiles.Ents[bagIndex];

    /// <summary>Gets a loot pile Ent by bag index.</summary>
    public EntMutIdx GetLoot(int bagIndex) => lootPiles.Ents[bagIndex];

    /// <summary>Clears previous spatial chains and buckets all live flats, actors, projectiles, and loot piles.</summary>
    public void BucketCellEnts()
    {
        ClearPreviousBuckets();
        BucketFlats();
        BucketActors();
        BucketProjectiles();
        BucketLootPiles();
    }

    /// <summary>Buckets frame-0 carryover column-list entries into the spatial cell chains.</summary>
    public void BucketStaleCarryoverActors(IReadOnlyList<StaleColumnListActor> staleActors)
    {
        if (staleActors.Count == 0)
            return;

        Span<int> slotToBag = stackalloc int[32];
        slotToBag.Fill(-1);
        var actorList = actors.Ents;

        for (var i = 0; i < actorList.Length; i++)
        {
            var cur = actorList[i];

            if (cur.IsAlive && cur.HasActorSlot && (uint)cur.ActorSlot < 32u)
                slotToBag[cur.ActorSlot] = i;
        }

        for (var i = 0; i < staleActors.Count; i++)
        {
            var stale = staleActors[i];
            var col = stale.Position.X >> 7;
            var row = stale.Position.Y >> 7;

            if (!grid.InBounds(col, row))
                continue;

            var liveBagIndex = (uint)stale.Slot < 32u ? slotToBag[stale.Slot] : -1;

            if (liveBagIndex >= 0)
            {
                var livePos = actorList[liveBagIndex].Position;

                if ((livePos.X >> 7) != col || (livePos.Y >> 7) != row)
                    AddCellNode((row << 7) | col, CellEntKind.Actor, liveBagIndex);

                continue;
            }

            AddCellNode((row << 7) | col, CellEntKind.StaleCarryoverActor, i);
        }
    }

    /// <summary>Collects all bucketed nodes in <paramref name="cellIdx"/> into the sort scratch buffer in classic draw order.</summary>
    public int CollectSortedCellNodes(int cellIdx)
    {
        var head = state.Buckets.CellHead[cellIdx];

        if (head < 0)
            return 0;

        var nodes = state.Buckets.CellNodes;
        var scratch = state.Buckets.CellSortScratch;
        var count = 0;

        for (var idx = head; idx >= 0 && count < LevelRenderConstants.MaxEntsPerCellSort; idx = nodes[idx].Next)
            scratch[count++] = nodes[idx];

        scratch.AsSpan(0, count).Reverse();

        for (var i = 1; i < count; i++)
        {
            var key = scratch[i];
            var keyOrder = GetCellEntDrawOrder(in key);
            var j = i - 1;

            while (j >= 0 && GetCellEntDrawOrder(in scratch[j]) > keyOrder)
            {
                scratch[j + 1] = scratch[j];
                j--;
            }

            scratch[j + 1] = key;
        }

        return count;
    }

    private void ClearPreviousBuckets()
    {
        var cellHead = state.Buckets.CellHead;
        var dirtyCells = state.Buckets.DirtyCells;

        for (var i = 0; i < state.Buckets.Counts.DirtyCellCount; i++)
            cellHead[dirtyCells[i]] = -1;

        var cellHasFlat = state.Buckets.CellHasFlatEnt;
        var dirtyFlatFlags = state.Buckets.DirtyFlatFlags;

        for (var i = 0; i < state.Buckets.Counts.DirtyFlatFlagCount; i++)
            cellHasFlat[dirtyFlatFlags[i]] = false;

        state.Buckets.Counts = default;
    }

    private void BucketFlats()
    {
        var flatList = flats.Ents;
        var cellHasFlat = state.Buckets.CellHasFlatEnt;
        var dirtyFlatFlags = state.Buckets.DirtyFlatFlags;

        for (var i = 0; i < flatList.Length; i++)
        {
            var ent = flatList[i];

            if (!ent.IsAlive)
                continue;

            var col = ent.Position.X >> 7;
            var row = ent.Position.Y >> 7;

            if (!grid.InBounds(col, row))
                continue;

            var cellIdx = (row << 7) | col;

            if ((ent.Flags & LevelEntFlags.EffectFlat) == 0
                && !cellHasFlat[cellIdx]
                && state.Buckets.Counts.DirtyFlatFlagCount < dirtyFlatFlags.Length)
            {
                cellHasFlat[cellIdx] = true;
                dirtyFlatFlags[state.Buckets.Counts.DirtyFlatFlagCount++] = cellIdx;
            }

            AddCellNode(cellIdx, CellEntKind.StaticFlat, i);
        }
    }

    private void BucketActors()
    {
        var actorList = actors.Ents;

        for (var i = 0; i < actorList.Length; i++)
        {
            var ent = actorList[i];

            if (!ent.IsAlive)
                continue;

            var col = ent.Position.X >> 7;
            var row = ent.Position.Y >> 7;

            if (grid.InBounds(col, row))
                AddCellNode((row << 7) | col, CellEntKind.Actor, i);
        }
    }

    private void BucketProjectiles()
    {
        var projList = projectiles.Ents;

        for (var i = 0; i < projList.Length; i++)
        {
            var ent = projList[i];

            if (!ent.IsAlive)
                continue;

            if (ent.HasLaunchOrigin)
            {
                var launchTile = ent.LaunchOrigin.Tile;

                if (grid.InBounds(launchTile.X, launchTile.Y))
                    AddCellNode((launchTile.Y << 7) | launchTile.X, CellEntKind.ProjectilePreLaunch, i);
            }

            var col = ent.Position.X >> 7;
            var row = ent.Position.Y >> 7;

            if (grid.InBounds(col, row))
                AddCellNode((row << 7) | col, CellEntKind.Projectile, i);
        }
    }

    private void BucketLootPiles()
    {
        var lootList = lootPiles.Ents;

        for (var i = 0; i < lootList.Length; i++)
        {
            var ent = lootList[i];

            if (!ent.IsAlive)
                continue;

            var col = ent.Position.X >> 7;
            var row = ent.Position.Y >> 7;

            if (grid.InBounds(col, row))
                AddCellNode((row << 7) | col, CellEntKind.LootPile, i);
        }
    }

    private void AddCellNode(int cellIdx, CellEntKind kind, int bagIndex)
    {
        var nodeCount = state.Buckets.Counts.CellNodeCount;

        if (nodeCount >= LevelRenderConstants.MaxCellEntNodes)
            return;

        var cellHead = state.Buckets.CellHead;
        var prevHead = cellHead[cellIdx];

        if (prevHead < 0 && state.Buckets.Counts.DirtyCellCount < state.Buckets.DirtyCells.Length)
            state.Buckets.DirtyCells[state.Buckets.Counts.DirtyCellCount++] = cellIdx;

        state.Buckets.CellNodes[nodeCount] = new() { Kind = kind, BagIndex = bagIndex, Next = prevHead };
        cellHead[cellIdx] = nodeCount;
        state.Buckets.Counts.CellNodeCount = nodeCount + 1;
    }

    private int GetCellEntDrawOrder(in CellEntNode node) => node.Kind switch
    {
        CellEntKind.StaticFlat => GetStaticFlatDrawOrder(flats.Ents[node.BagIndex]),
        CellEntKind.LootPile => 50,
        CellEntKind.ProjectilePreLaunch => 100 + GetLaunchCasterSlotOrder(projectiles.Ents[node.BagIndex]) * 2 - 1,
        CellEntKind.Actor => GetActorCellDrawOrder(actors.Ents[node.BagIndex]),
        CellEntKind.StaleCarryoverActor => 100 + (node.BagIndex + 1) * 2,
        CellEntKind.Projectile => 300 + (projectiles.Ents[node.BagIndex].HasProjectileSlot
            ? projectiles.Ents[node.BagIndex].ProjectileSlot + 1
            : 99),
        _ => 500,
    };

    private static int GetStaticFlatDrawOrder(EntMutIdx ent)
    {
        if ((ent.Flags & LevelEntFlags.EffectFlat) == 0)
            return 0;

        return ent.HasEffectOwnerSlot ? 100 + (ent.EffectOwnerSlot + 1) * 2 + 1 : 200;
    }

    private static int GetLaunchCasterSlotOrder(EntMutIdx proj) =>
        proj.HasLaunchOrigin && proj.LaunchOrigin.CasterSlot >= 0 ? proj.LaunchOrigin.CasterSlot + 1 : 24;

    private static int GetActorCellDrawOrder(EntMutIdx ent)
    {
        var slot = ent.HasActorSlot ? ent.ActorSlot + 1 : 24;
        var isAttackingHumanoidCopy = (ent.Flags & LevelEntFlags.Humanoid) != 0
            && (sbyte)(byte)ent.AnimFrame >= 6;
        return (isAttackingHumanoidCopy ? 220 : 100) + slot * 2;
    }
}
