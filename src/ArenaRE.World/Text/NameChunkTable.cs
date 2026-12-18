namespace ArenaRE;

/// <summary>Parsed syllable chunk table from NAMECHNK.DAT for procedural name generation.</summary>
public class NameChunkTable(string[][] records)
{
    /// <summary>Gets whether the chunk table contains at least one syllable record.</summary>
    public bool HasRecords => records.Length > 0;

    /// <summary>Parses a binary NAMECHNK.DAT buffer into a <see cref="NameChunkTable"/>.</summary>
    public static NameChunkTable Parse(ReadOnlySpan<byte> raw)
    {
        var records = new List<string[]>(64);
        var pos = 0;

        while (pos + 2 <= raw.Length)
        {
            var recLen = BinaryPrimitives.ReadUInt16LittleEndian(raw.Slice(pos, 2));

            if (recLen < 3 || pos + recLen > raw.Length)
                break;

            records.Add(ReadRecordStrings(raw.Slice(pos, recLen)));
            pos += recLen;
        }

        return new([.. records]);
    }

    /// <summary>Appends one randomly picked syllable from <paramref name="chunkCursor"/> and advances it.</summary>
    public void AppendChunk(StringBuilder sb, ArenaRng rng, ref int chunkCursor)
    {
        if ((uint)chunkCursor >= (uint)records.Length)
        {
            chunkCursor++;
            return;
        }

        var entries = records[chunkCursor++];

        if (entries.Length == 0)
            return;

        var pick = rng.Range(0, entries.Length);
        sb.Append(entries[Math.Clamp(pick, 0, entries.Length - 1)]);
    }

    private static string[] ReadRecordStrings(ReadOnlySpan<byte> rec)
    {
        var count = rec[2];
        var cursor = 3;
        var strings = new string[count];

        for (var i = 0; i < count; i++)
        {
            if (cursor >= rec.Length)
            {
                strings[i] = string.Empty;
                continue;
            }

            var nul = rec[cursor..].IndexOf((byte)0);
            var strLen = nul >= 0 ? nul : rec.Length - cursor;
            strings[i] = Encoding.ASCII.GetString(rec.Slice(cursor, strLen));
            cursor += strLen + 1;
        }

        return strings;
    }
}
