namespace ArenaRE;

/// <summary>Parser for Arena 85-byte spell tables (SPELLS.LST, SPELLSG.xx, SPELLS.xx).</summary>
public static class SpellListDat
{
    public const int RecordBytes = 0x55;
    public const int EffectSlots = 3;

    /// <summary>Parses all 85-byte spell records from <paramref name="data"/>.</summary>
    public static List<SpellDefinition> Parse(ReadOnlySpan<byte> data)
    {
        var count = data.Length / RecordBytes;
        var list = new List<SpellDefinition>(count);

        for (var i = 0; i < count; i++)
            list.Add(ParseRecord(i, data.Slice(i * RecordBytes, RecordBytes)));

        return list;
    }

    private static SpellDefinition ParseRecord(int index, ReadOnlySpan<byte> rec)
    {
        var baseMin = ReadU16Triple(rec.Slice(0x00, 6));
        var baseMax = ReadU16Triple(rec.Slice(0x06, 6));
        var perMin = ReadU16Triple(rec.Slice(0x0C, 6));
        var perMax = ReadU16Triple(rec.Slice(0x12, 6));
        var divisors = ReadU16Triple(rec.Slice(0x18, 6));
        var durations = ReadU16Triple(rec.Slice(0x1E, 6));
        var targetType = BinaryPrimitives.ReadUInt16LittleEndian(rec.Slice(0x24, 2));
        var element = rec[0x26];
        var flags = BinaryPrimitives.ReadUInt16LittleEndian(rec.Slice(0x27, 2));
        var kinds = rec.Slice(0x29, 3).ToArray();
        var subKinds = rec.Slice(0x2C, 3).ToArray();
        var parms = rec.Slice(0x2F, 3).ToArray();
        var cost = BinaryPrimitives.ReadUInt16LittleEndian(rec.Slice(0x32, 2));
        var nameRaw = rec.Slice(0x34, RecordBytes - 0x34);
        var nul = nameRaw.IndexOf((byte)0);
        var name = Encoding.ASCII.GetString(nul >= 0 ? nameRaw[..nul] : nameRaw);
        return new(
            index,
            name,
            cost,
            targetType,
            element,
            flags,
            kinds,
            subKinds,
            parms,
            baseMin,
            baseMax,
            perMin,
            perMax,
            divisors,
            durations);
    }

    private static ushort[] ReadU16Triple(ReadOnlySpan<byte> slice) =>
    [
        BinaryPrimitives.ReadUInt16LittleEndian(slice.Slice(0, 2)),
        BinaryPrimitives.ReadUInt16LittleEndian(slice.Slice(2, 2)),
        BinaryPrimitives.ReadUInt16LittleEndian(slice.Slice(4, 2)),
    ];
}
