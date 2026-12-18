namespace ArenaRE;

/// <summary>Single 28-byte classic floor loot pile save record (200 records = 5600 bytes in classic saves).</summary>
public struct DosFloorPileRecord
{
    /// <summary>Exact serialized byte size of one classic floor pile record (28 bytes).</summary>
    public const int DosRecordBytes = 28;

    /// <summary>Sentinel <see cref="Gold"/> word indicating an item record with no gold (0xFFFF).</summary>
    public const ushort NoGoldSentinel = 0xFFFF;

    /// <summary>Sentinel <see cref="NameIndex"/> byte indicating no static suffix/name override (0xFF).</summary>
    public const byte NoNameSentinel = 0xFF;

    /// <summary>Default gold written when repairing an empty pile record (15 gp).</summary>
    public const ushort DefaultEmptyGold = 15;

    /// <summary>Non-zero (1) when the slot is active.</summary>
    public byte InUse;

    /// <summary>Location place kind (<see cref="PilePlaceKind"/> 0..5).</summary>
    public byte PlaceKind;

    /// <summary>Packed map square word <c>((ty &amp; 0xFF) &lt;&lt; 8) | ((tx &amp; 0x7F) &lt;&lt; 1)</c>.</summary>
    public ushort PackedSquare;

    /// <summary>Zero-based dungeon floor level number.</summary>
    public byte Level;

    /// <summary>Gold piece count, or <see cref="NoGoldSentinel"/> when carrying an item.</summary>
    public ushort Gold;

    /// <summary>Optional attribute-suffix display label index, or <see cref="NoNameSentinel"/>.</summary>
    public byte NameIndex;

    /// <summary>Non-zero (1) for player-dropped items, 0 for generated dungeon piles.</summary>
    public byte DroppedFlag;

    /// <summary>Embedded 19-byte item record.</summary>
    public InventoryItem Item;

    /// <summary>Packs map tile coordinates (<paramref name="tx"/>, <paramref name="ty"/>) into a classic square word.</summary>
    public static ushort PackSquare(int tx, int ty) => (ushort)(((ty & 0xFF) << 8) | ((tx & 0x7F) << 1));

    /// <summary>Unpacks a classic square word into map tile coordinates <c>(tx, ty)</c>.</summary>
    public static Vec2i UnpackSquare(ushort packedSquare) => new((packedSquare >> 1) & 0x7F, (packedSquare >> 8) & 0xFF);

    /// <summary>Reads a 28-byte classic floor pile record from <paramref name="raw"/>.</summary>
    public static DosFloorPileRecord FromDosBytes(ReadOnlySpan<byte> raw)
    {
        if (raw.Length < DosRecordBytes)
            return default;

        return new()
        {
            InUse = raw[0x00],
            PlaceKind = raw[0x01],
            PackedSquare = BinaryPrimitives.ReadUInt16LittleEndian(raw.Slice(0x02, 2)),
            Level = raw[0x04],
            Gold = BinaryPrimitives.ReadUInt16LittleEndian(raw.Slice(0x05, 2)),
            NameIndex = raw[0x07],
            DroppedFlag = raw[0x08],
            Item = WorldInventoryItemCodec.FromDosBytes(raw.Slice(0x09, InventoryItem.DosRecordBytes)),
        };
    }

    /// <summary>Writes this 28-byte classic floor pile record into <paramref name="dst"/>.</summary>
    public readonly void WriteDosBytes(Span<byte> dst)
    {
        dst[..DosRecordBytes].Clear();

        if (InUse == 0)
            return;

        dst[0x00] = InUse;
        dst[0x01] = PlaceKind;
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(0x02, 2), PackedSquare);
        dst[0x04] = Level;
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(0x05, 2), Gold);
        dst[0x07] = NameIndex;
        dst[0x08] = DroppedFlag;
        WorldInventoryItemCodec.WriteDosBytes(Item, dst.Slice(0x09, InventoryItem.DosRecordBytes));
    }
}
