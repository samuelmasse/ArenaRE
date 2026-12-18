namespace ArenaRE;

/// <summary>Binary codec for classic 19-byte inventory slot records.</summary>
public static class WorldInventoryItemCodec
{
    /// <summary>Reads a 19-byte DOS inventory slot record into an <see cref="InventoryItem"/>.</summary>
    public static InventoryItem FromDosBytes(ReadOnlySpan<byte> raw)
    {
        if (raw.Length < InventoryItem.DosRecordBytes || (raw[0x0E] & InventoryItem.FlagOccupied) == 0)
            return default;

        return new()
        {
            RawType = raw[0x00],
            DosFlags = raw[0x0E],
            Value = BinaryPrimitives.ReadUInt32LittleEndian(raw.Slice(0x0A, 4)),
            Metrics = new()
            {
                WeightOrStack = BinaryPrimitives.ReadUInt16LittleEndian(raw.Slice(0x01, 2)),
                HandsOrCharges = raw[0x03],
                RatingOrMinDmg = raw[0x04],
                MaxDmgOrSeedHi = raw[0x05],
            },
            Durability = new()
            {
                Condition = BinaryPrimitives.ReadUInt16LittleEndian(raw.Slice(0x06, 2)),
                MaxCondition = BinaryPrimitives.ReadUInt16LittleEndian(raw.Slice(0x08, 2)),
            },
            Enchant = new()
            {
                Suffix = raw[0x0F],
                Material = raw[0x10],
                Payload = raw[0x11],
                TargetAttr = raw[0x12],
            },
        };
    }

    /// <summary>Writes <paramref name="item"/> into a 19-byte DOS inventory slot buffer.</summary>
    public static void WriteDosBytes(in InventoryItem item, Span<byte> dst)
    {
        dst[..InventoryItem.DosRecordBytes].Clear();

        if (!item.IsOccupied)
            return;

        dst[0x00] = item.RawType;
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(0x01, 2), item.Metrics.WeightOrStack);
        dst[0x03] = item.Metrics.HandsOrCharges;
        dst[0x04] = item.Metrics.RatingOrMinDmg;
        dst[0x05] = item.Metrics.MaxDmgOrSeedHi;
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(0x06, 2), item.Durability.Condition);
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(0x08, 2), item.Durability.MaxCondition);
        BinaryPrimitives.WriteUInt32LittleEndian(dst.Slice(0x0A, 4), item.Value);
        dst[0x0E] = item.DosFlags;
        dst[0x0F] = item.Enchant.Suffix;
        dst[0x10] = item.Enchant.Material;
        dst[0x11] = item.Enchant.Payload;
        dst[0x12] = item.Enchant.TargetAttr;
    }
}
