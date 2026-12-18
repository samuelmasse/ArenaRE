namespace ArenaRE;

/// <summary>Verified unpacked image of The Elder Scrolls: Arena CD-ROM v1.07 (ACD.EXE).</summary>
public class AcdImage(
    byte[] bytes,
    IReadOnlyList<AcdRelocation> relocations,
    ushort initSs,
    ushort initSp,
    ushort initCs,
    ushort initIp)
{
    public const string ExpectedPackedSha256 = "40DFED48A66154FEEDA2DC33B9549570B4392874750101F264E7DE25ECE98A7D";
    public const string ExpectedUnpackedSha256 = "8999C88AEF7A55C7D45B0DA7383457B2D81E1824509036A8F9032BE80AE981CA";
    public const ushort DataSegment = 0x3276;
    public const ushort MathSegment = 0x3A09;
    public const ushort FontSegment = 0x3AAC;
    public const ushort DgroupSegment = 0x3BA0;
    public const int ExpectedUnpackedLength = 305520;

    /// <summary>Gets the unpacked executable bytes.</summary>
    public ReadOnlySpan<byte> Bytes => bytes;
    /// <summary>Gets the extracted DOS segment relocations.</summary>
    public IReadOnlyList<AcdRelocation> Relocations => relocations;
    /// <summary>Gets the initial stack segment.</summary>
    public ushort InitSs => initSs;
    /// <summary>Gets the initial stack pointer.</summary>
    public ushort InitSp => initSp;
    /// <summary>Gets the initial code segment.</summary>
    public ushort InitCs => initCs;
    /// <summary>Gets the initial instruction pointer.</summary>
    public ushort InitIp => initIp;

    /// <summary>Converts a real-mode segment:offset address into a linear offset within the image.</summary>
    public static int LinearOffset(ushort segment, ushort offset) => (segment << 4) + offset;

    /// <summary>Reads an unsigned 8-bit value at <paramref name="segment"/>:<paramref name="offset"/>.</summary>
    public byte ReadU8(ushort segment, ushort offset) => bytes[LinearOffset(segment, offset)];

    /// <summary>Reads a little-endian unsigned 16-bit value at <paramref name="segment"/>:<paramref name="offset"/>.</summary>
    public ushort ReadU16(ushort segment, ushort offset) =>
        BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(LinearOffset(segment, offset), 2));

    /// <summary>Reads a little-endian signed 16-bit value at <paramref name="segment"/>:<paramref name="offset"/>.</summary>
    public short ReadI16(ushort segment, ushort offset) =>
        BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(LinearOffset(segment, offset), 2));

    /// <summary>Reads a little-endian unsigned 32-bit value at <paramref name="segment"/>:<paramref name="offset"/>.</summary>
    public uint ReadU32(ushort segment, ushort offset) =>
        BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(LinearOffset(segment, offset), 4));

    /// <summary>Returns a raw byte slice at <paramref name="segment"/>:<paramref name="offset"/>.</summary>
    public ReadOnlySpan<byte> ReadSlice(ushort segment, ushort offset, int length) =>
        bytes.AsSpan(LinearOffset(segment, offset), length);

    /// <summary>Reads a null-terminated ASCII string at <paramref name="segment"/>:<paramref name="offset"/>.</summary>
    public string ReadCString(ushort segment, ushort offset)
    {
        var start = LinearOffset(segment, offset);
        var len = 0;

        while (start + len < bytes.Length && bytes[start + len] != 0)
            len++;

        return Encoding.Latin1.GetString(bytes, start, len);
    }

    /// <summary>Returns the offset after the null-terminated string at <paramref name="segment"/>:<paramref name="offset"/>.</summary>
    public ushort SkipCString(ushort segment, ushort offset)
    {
        var cur = offset;

        while (ReadU8(segment, cur) != 0)
            cur++;

        return (ushort)(cur + 1);
    }

    /// <summary>Reads <paramref name="count"/> contiguous bytes at <paramref name="segment"/>:<paramref name="offset"/>.</summary>
    public byte[] ReadBytes(ushort segment, ushort offset, int count) => ReadSlice(segment, offset, count).ToArray();

    /// <summary>Reads <paramref name="count"/> unsigned 16-bit values at <paramref name="segment"/>:<paramref name="offset"/>.</summary>
    public ushort[] ReadU16Array(ushort segment, ushort offset, int count)
    {
        var result = new ushort[count];

        for (var i = 0; i < count; i++)
            result[i] = ReadU16(segment, (ushort)(offset + i * 2));

        return result;
    }

    /// <summary>Reads <paramref name="count"/> signed 16-bit values at <paramref name="segment"/>:<paramref name="offset"/>.</summary>
    public short[] ReadI16Array(ushort segment, ushort offset, int count)
    {
        var result = new short[count];

        for (var i = 0; i < count; i++)
            result[i] = ReadI16(segment, (ushort)(offset + i * 2));

        return result;
    }

    /// <summary>Reads <paramref name="count"/> null-separated ASCII strings at the given address.</summary>
    public string[] ReadNullSeparatedStrings(ushort segment, ushort offset, int count)
    {
        var result = new string[count];
        var cursor = offset;

        for (var i = 0; i < count; i++)
        {
            var entry = ReadCString(segment, cursor);
            result[i] = entry;
            cursor = (ushort)(cursor + entry.Length + 1);
        }

        return result;
    }

    /// <summary>Reads up to <paramref name="maxCount"/> double-NUL-terminated strings.</summary>
    public string[] ReadDoubleNullTerminatedStrings(ushort segment, ushort offset, int maxCount)
    {
        var result = new List<string>(maxCount);
        var cursor = offset;

        while (result.Count < maxCount)
        {
            if (ReadU8(segment, cursor) == 0)
                break;

            var entry = ReadCString(segment, cursor);
            result.Add(entry);
            cursor = (ushort)(cursor + entry.Length + 1);
        }

        return [.. result];
    }

    /// <summary>Reads <paramref name="count"/> strings referenced by a near-pointer table in <paramref name="segment"/>.</summary>
    public string[] ReadNearPtrStrings(ushort segment, ushort tableOffset, int count)
    {
        var result = new string[count];

        for (var i = 0; i < count; i++)
        {
            var ptr = ReadU16(segment, (ushort)(tableOffset + i * 2));
            result[i] = ReadCString(segment, ptr);
        }

        return result;
    }
}
