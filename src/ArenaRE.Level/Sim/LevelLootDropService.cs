namespace ArenaRE;

/// <summary>Handles player item/gold dropping, floor tile validation, and tile pile merging.</summary>
[Level]
public class LevelLootDropService(
    WorldSession session,
    LevelVoxelGrid grid,
    LevelActorBag actors,
    LevelLootStore store,
    LevelLootPileRoller pileRoller)
{
    private const ushort FlagLevelWilderness = 0b0000_0010_0000_0000;
    private const ushort FlagLevelDropLost = 0b0000_0000_0001_0000;
    private const ushort FlagMapOutdoors = 0b0000_0000_0000_0100;

    /// <summary>Tests whether an item can be dropped at tile (<paramref name="tx"/>, <paramref name="ty"/>).</summary>
    public bool CanDropAt(int tx, int ty, bool checkActors, out bool itemWillBeLost)
    {
        itemWillBeLost = false;
        var mapFlags = session.State.Save.Meta.SavedMapFlags;
        var levelFlags = session.State.Save.Meta.SavedLevelFlags;
        var isOutdoor = (mapFlags & FlagMapOutdoors) != 0 || grid.Meta.IsOutdoorSky;
        var isWild = (levelFlags & FlagLevelWilderness) != 0 || grid.Meta.AreaKind == ArenaAreaKind.Wilderness;

        if (!isWild && !isOutdoor && checkActors && HasLiveActorAt(tx, ty))
            return false;

        if (grid.InBounds(tx, ty) && (grid.GetWall(tx, ty) & 0xFF) != 0)
            return false;

        itemWillBeLost = isWild
            || isOutdoor
            || (levelFlags & FlagLevelDropLost) != 0
            || (grid.InBounds(tx, ty) && grid.GetChasmKind(tx, ty) != 0);
        return true;
    }

    /// <summary>Drops <paramref name="item"/> onto the floor at <paramref name="worldPos"/>, merging when possible.</summary>
    public int DropItemToFloor(Vec3i worldPos, InventoryItem item)
    {
        if (!item.IsOccupied)
            return -1;

        item.IsEquipped = false;
        item.IsOccupied = true;

        var tx = worldPos.X >> 7;
        var ty = worldPos.Y >> 7;
        var floorLevel = (byte)session.Geography.Place.CurrentFloorLevel;
        var merged = TryMergeDroppedItem(tx, ty, floorLevel, item);

        if (merged >= 0)
        {
            store.Piles[merged].NeedsWallFlatPlacement = true;
            return merged;
        }

        if (store.CountTotalDosRecords() >= LevelLootRules.MaxDosFloorPiles)
            return -1;

        var placeKind = pileRoller.DeterminePilePlaceKind();
        var center = new Vec3i(tx * 128 + 64, ty * 128 + 64, 0);
        var idx = store.SpawnPileEntWithFlat(center, "Loot Pile", 0, 0, store.ResolveItemFlatId(3), [item], placeKind);
        var pile = store.Piles[idx];
        pile.Tile = new(tx, ty);
        pile.FloorLevel = floorLevel;
        pile.IsPlayerDropped = true;
        pile.NeedsWallFlatPlacement = true;
        return idx;
    }

    /// <summary>Drops <paramref name="gold"/> pieces onto the floor at <paramref name="worldPos"/>, merging when possible.</summary>
    public int DropGoldToFloor(Vec3i worldPos, int gold)
    {
        if (gold <= 0)
            return -1;

        var tx = worldPos.X >> 7;
        var ty = worldPos.Y >> 7;
        var floorLevel = (byte)session.Geography.Place.CurrentFloorLevel;
        var piles = store.Piles;

        for (var i = 0; i < piles.Count; i++)
        {
            var existing = piles[i];

            if (existing.IsEmpty || existing.IsCorpse || existing.KeyId != 0)
                continue;

            if (existing.Tile.X != tx || existing.Tile.Y != ty || existing.FloorLevel != floorLevel)
                continue;

            existing.Gold += gold;
            existing.IsPlayerDropped = true;
            existing.NeedsWallFlatPlacement = true;
            store.UpdateEntGold(i, existing.Gold);
            return i;
        }

        if (store.CountTotalDosRecords() >= LevelLootRules.MaxDosFloorPiles)
            return -1;

        var placeKind = pileRoller.DeterminePilePlaceKind();
        var center = new Vec3i(tx * 128 + 64, ty * 128 + 64, 0);
        var idx = store.SpawnPileEntWithFlat(center, "Gold Pile", gold, 0, store.ResolveItemFlatId(3), [], placeKind);
        var pile = store.Piles[idx];
        pile.Tile = new(tx, ty);
        pile.FloorLevel = floorLevel;
        pile.IsPlayerDropped = true;
        pile.NeedsWallFlatPlacement = true;
        return idx;
    }

    private int TryMergeDroppedItem(int tx, int ty, byte floorLevel, InventoryItem item)
    {
        var piles = store.Piles;

        for (var i = 0; i < piles.Count; i++)
        {
            var existing = piles[i];

            if (existing.IsEmpty || existing.IsCorpse || existing.KeyId != 0)
                continue;

            if (existing.Tile.X != tx || existing.Tile.Y != ty || existing.FloorLevel != floorLevel)
                continue;

            if (item.DosCategory == InventoryItem.DosCategoryStack && TryStackDroppedItem(existing, item))
                return i;

            if (existing.Items.Count < LevelLootRules.MaxItemsPerPile)
            {
                existing.Items.Add(item);
                existing.IsPlayerDropped = true;
                return i;
            }
        }

        return -1;
    }

    private static bool TryStackDroppedItem(LootPileData existing, InventoryItem item)
    {
        for (var s = 0; s < existing.Items.Count; s++)
        {
            var stackItem = existing.Items[s];

            if (!stackItem.CanStackWith(item))
                continue;

            var maxCount = (int)InventoryItem.MaxStackCountWord;
            var next = (ushort)Math.Min(maxCount, stackItem.Metrics.WeightOrStack + item.StackCount);
            stackItem.Metrics.WeightOrStack = next;
            existing.Items[s] = stackItem;
            existing.IsPlayerDropped = true;
            return true;
        }

        return false;
    }

    private bool HasLiveActorAt(int tx, int ty)
    {
        var ents = actors.Ents;

        for (var i = 0; i < ents.Length; i++)
        {
            var ent = ents[i];

            if (ent.IsAlive && (ent.Flags & LevelEntFlags.Dead) == 0
                && (ent.Position.X >> 7) == tx && (ent.Position.Y >> 7) == ty)
            {
                return true;
            }
        }

        return false;
    }
}
