namespace ArenaRE;

/// <summary>Serializes active floor loot containers into the 5600-byte classic save floor-pile block.</summary>
public static class LevelLootSaveCodec
{
    /// <summary>Serializes all active floor loot piles in <paramref name="piles"/> into <paramref name="dst"/>.</summary>
    public static int SerializeFloorPiles(IReadOnlyList<LootPileData> piles, Span<byte> dst)
    {
        var clearLen = Math.Min(dst.Length, LevelLootRules.DosFloorPilesBytes);
        dst[..clearLen].Clear();

        var maxSlots = Math.Min(LevelLootRules.MaxDosFloorPiles, dst.Length / DosFloorPileRecord.DosRecordBytes);
        var written = 0;

        for (var i = 0; i < piles.Count && written < maxSlots; i++)
        {
            var pile = piles[i];

            if (pile.IsEmpty || pile.IsCorpse || pile.KeyId != 0)
                continue;

            written = WritePileDosRecords(pile, dst, written, maxSlots);
        }

        return written;
    }

    private static int WritePileDosRecords(LootPileData pile, Span<byte> dst, int written, int maxSlots)
    {
        var packedSq = DosFloorPileRecord.PackSquare(pile.Tile.X, pile.Tile.Y);
        var droppedByte = pile.IsPlayerDropped ? (byte)1 : (byte)0;

        if (pile.Gold > 0 && written < maxSlots)
        {
            var goldRec = new DosFloorPileRecord
            {
                InUse = 1,
                PlaceKind = (byte)pile.PlaceKind,
                PackedSquare = packedSq,
                Level = pile.FloorLevel,
                Gold = (ushort)Math.Clamp(pile.Gold, 1, DosFloorPileRecord.NoGoldSentinel - 1),
                NameIndex = DosFloorPileRecord.NoNameSentinel,
                DroppedFlag = droppedByte,
            };
            goldRec.WriteDosBytes(dst.Slice(written * DosFloorPileRecord.DosRecordBytes, DosFloorPileRecord.DosRecordBytes));
            written++;
        }

        for (var itemIdx = 0; itemIdx < pile.Items.Count && written < maxSlots; itemIdx++)
        {
            var item = pile.Items[itemIdx];

            if (!item.IsOccupied)
                continue;

            var itemRec = new DosFloorPileRecord
            {
                InUse = 1,
                PlaceKind = (byte)pile.PlaceKind,
                PackedSquare = packedSq,
                Level = pile.FloorLevel,
                Gold = DosFloorPileRecord.NoGoldSentinel,
                NameIndex = pile.NameIndex,
                DroppedFlag = droppedByte,
                Item = item,
            };
            LevelLootRules.FixEmptyPileGold(ref itemRec);
            itemRec.WriteDosBytes(dst.Slice(written * DosFloorPileRecord.DosRecordBytes, DosFloorPileRecord.DosRecordBytes));
            written++;
        }

        return written;
    }
}
