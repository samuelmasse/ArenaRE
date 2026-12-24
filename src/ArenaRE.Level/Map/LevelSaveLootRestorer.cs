namespace ArenaRE;

/// <summary>Restores persisted 5600-byte DOS SAVEENGN floor loot pile records into <see cref="LevelLootStore"/>.</summary>
[Level]
public class LevelSaveLootRestorer(
    WorldSession session,
    LevelVoxelGrid grid,
    LevelLootStore lootStore)
{
    private readonly record struct PileGroupKey(int TileX, int TileY, byte FloorLevel, byte PlaceKind);

    /// <summary>Deserializes all active 28-byte floor pile records and spawns live loot Ents on the current floor.</summary>
    public void RestoreFloorPiles(ReadOnlySpan<byte> floorPilesBlock)
    {
        if (floorPilesBlock.Length < DosFloorPileRecord.DosRecordBytes)
            return;

        var groups = GroupRecords(floorPilesBlock);

        if (groups.Count == 0)
            return;

        var currentFloor = (byte)session.Geography.Place.CurrentFloorLevel;

        foreach (var (key, records) in groups)
            RestoreGroup(key, records, currentFloor);
    }

    private static Dictionary<PileGroupKey, List<DosFloorPileRecord>> GroupRecords(ReadOnlySpan<byte> block)
    {
        var groups = new Dictionary<PileGroupKey, List<DosFloorPileRecord>>();
        var maxSlots = Math.Min(LevelLootRules.MaxDosFloorPiles, block.Length / DosFloorPileRecord.DosRecordBytes);

        for (var i = 0; i < maxSlots; i++)
        {
            var rec = DosFloorPileRecord.FromDosBytes(
                block.Slice(i * DosFloorPileRecord.DosRecordBytes, DosFloorPileRecord.DosRecordBytes));

            if (rec.InUse == 0)
                continue;

            var tile = DosFloorPileRecord.UnpackSquare(rec.PackedSquare);
            var key = new PileGroupKey(tile.X, tile.Y, rec.Level, rec.PlaceKind);

            if (!groups.TryGetValue(key, out var list))
            {
                list = [];
                groups[key] = list;
            }

            list.Add(rec);
        }

        return groups;
    }

    private void RestoreGroup(PileGroupKey key, List<DosFloorPileRecord> records, byte currentFloor)
    {
        CollectGroupPayload(records, out var gold, out var items, out var isDropped, out var nameIndex);

        if (gold == 0 && items.Count == 0)
            return;

        var placeKind = (PilePlaceKind)Math.Clamp((int)key.PlaceKind, 0, (int)PilePlaceKind.Wilderness);

        if (key.FloorLevel == currentFloor && grid.InBounds(key.TileX, key.TileY))
        {
            var flatIdx = ConsumeMapFlatAt(key.TileX, key.TileY, out var isFloorPlaneFlat);
            var worldPos = new Vec3i(
                key.TileX * LevelVoxelGrid.TileUnits + LevelVoxelGrid.TileHalfUnits,
                key.TileY * LevelVoxelGrid.TileUnits + LevelVoxelGrid.TileHalfUnits,
                lootStore.ComputeTileElevation(key.TileX, key.TileY));
            var idx = lootStore.SpawnPileEntWithFlat(worldPos, "Treasure Pile", gold, 0, flatIdx, items, placeKind);
            var pile = lootStore.Piles[idx];
            pile.FloorLevel = key.FloorLevel;
            pile.IsPlayerDropped = isDropped;
            pile.IsFloorPlaneFlat = isFloorPlaneFlat;
            pile.NameIndex = nameIndex;
            return;
        }

        lootStore.AddPile(new("Treasure Pile", gold, 0, items)
        {
            Tile = new(key.TileX, key.TileY),
            FloorLevel = key.FloorLevel,
            PlaceKind = placeKind,
            IsPlayerDropped = isDropped,
            NameIndex = nameIndex,
        });
    }

    private static void CollectGroupPayload(
        List<DosFloorPileRecord> records,
        out int gold,
        out List<InventoryItem> items,
        out bool isDropped,
        out byte nameIndex)
    {
        gold = 0;
        items = [];
        isDropped = false;
        nameIndex = DosFloorPileRecord.NoNameSentinel;

        for (var i = 0; i < records.Count; i++)
        {
            var r = records[i];

            if (r.DroppedFlag != 0)
                isDropped = true;

            if (r.NameIndex != DosFloorPileRecord.NoNameSentinel)
                nameIndex = r.NameIndex;

            if (r.Gold != DosFloorPileRecord.NoGoldSentinel && r.Gold > 0)
                gold += r.Gold;

            if (r.Item.IsOccupied)
                items.Add(r.Item);
        }
    }

    private int ConsumeMapFlatAt(int tx, int ty, out bool isFloorPlaneFlat)
    {
        isFloorPlaneFlat = false;
        var wall = grid.GetWall(tx, ty);

        if ((wall >> 12) == 8)
        {
            var flatIdx = wall & 0xFF;
            grid.SetWall(tx, ty, 0);
            return flatIdx;
        }

        var floor = grid.GetFloor(tx, ty);

        if ((floor & 0xFF) != 0)
        {
            var flatIdx = (floor & 0xFF) - 1;
            grid.SetFloor(tx, ty, (ushort)(floor & 0xFF00));
            isFloorPlaneFlat = true;
            return flatIdx;
        }

        return lootStore.ResolveLootFlatIndex();
    }
}
