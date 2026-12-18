namespace ArenaRE;

/// <summary>Decoded .FLC movie header and frame chunk table ready for sequential playback.</summary>
public class FlcMovie(
    Vec2i size,
    Vec2i origin,
    int frameCount,
    int speedMs,
    IReadOnlyList<FlcFrameRecord> frames,
    byte[] rawData)
{
    public const ushort MagicAf12 = 0xAF12;
    public const ushort PrefixMagic = 0xF100;
    public const ushort FrameMagic = 0xF1FA;
    public const int HeaderBytes = 128;

    /// <summary>Gets the pixel dimensions of the movie frame buffer.</summary>
    public Vec2i Size => size;
    /// <summary>Gets the screen-space origin extracted from the optional 0xF100 prefix chunk.</summary>
    public Vec2i Origin => origin;
    /// <summary>Gets the nominal frame count from the FLC header (excluding any ring frame).</summary>
    public int FrameCount => frameCount;
    /// <summary>Gets the inter-frame delay in milliseconds from the FLC header.</summary>
    public int SpeedMs => speedMs;
    /// <summary>Gets the indexed frame headers parsed from the stream.</summary>
    public IReadOnlyList<FlcFrameRecord> Frames => frames;

    /// <summary>Returns the raw byte slice for frame <paramref name="frameIndex"/>'s sub-chunks.</summary>
    public ReadOnlySpan<byte> GetFrameChunkBytes(int frameIndex)
    {
        var rec = frames[frameIndex];
        return rawData.AsSpan(rec.ChunkDataOffset, rec.ChunkDataLength);
    }

    /// <summary>Parses a .FLC byte stream into an indexed movie object.</summary>
    public static FlcMovie Parse(byte[] data)
    {
        if (data.Length < HeaderBytes)
            throw new InvalidDataException($"Truncated .FLC header ({data.Length} bytes).");

        var magic = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(4, 2));

        if (magic != MagicAf12)
            throw new InvalidDataException($"Unexpected .FLC magic 0x{magic:X4} (expected 0xAF12).");

        var frameCount = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(6, 2));
        var width = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(8, 2));
        var height = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(10, 2));
        var speed = (int)BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(16, 4));
        var firstFrameOff = (int)BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(0x50, 4));

        if (width == 0 || height == 0)
            throw new InvalidDataException($"Invalid .FLC dimensions {width}x{height}.");

        var origin = ParsePrefixOrigin(data, width, height);
        var startOff = firstFrameOff >= HeaderBytes && firstFrameOff < data.Length
            ? firstFrameOff
            : SkipOptionalPrefix(data);
        var frames = ScanFrames(data, startOff, frameCount);
        return new(new(width, height), origin, frameCount, speed, frames, data);
    }

    private static Vec2i ParsePrefixOrigin(ReadOnlySpan<byte> data, int width, int height)
    {
        if (data.Length < HeaderBytes + 18)
            return Vec2i.Zero;

        var prefixMagic = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(HeaderBytes + 4, 2));

        if (prefixMagic != PrefixMagic)
            return Vec2i.Zero;

        var subType = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(HeaderBytes + 10, 2));

        if (subType != 3)
            return Vec2i.Zero;

        var centerX = BinaryPrimitives.ReadInt16LittleEndian(data.Slice(HeaderBytes + 14, 2));
        var centerY = BinaryPrimitives.ReadInt16LittleEndian(data.Slice(HeaderBytes + 16, 2));
        return new(centerX - (width >> 1), centerY - (height >> 1));
    }

    private static int SkipOptionalPrefix(ReadOnlySpan<byte> data)
    {
        if (data.Length < HeaderBytes + 6)
            return HeaderBytes;

        var chunkSize = (int)BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(HeaderBytes, 4));
        var chunkType = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(HeaderBytes + 4, 2));

        if (chunkType == PrefixMagic && chunkSize >= 6 && HeaderBytes + chunkSize <= data.Length)
            return HeaderBytes + chunkSize;

        return HeaderBytes;
    }

    private static List<FlcFrameRecord> ScanFrames(ReadOnlySpan<byte> data, int startOffset, int expectedFrames)
    {
        var list = new List<FlcFrameRecord>(expectedFrames + 1);
        var cursor = startOffset;

        while (cursor + 16 <= data.Length && list.Count < expectedFrames + 1)
        {
            var chunkSize = (int)BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(cursor, 4));
            var chunkType = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(cursor + 4, 2));

            if (chunkSize < 16 || cursor + chunkSize > data.Length)
                break;

            if (chunkType == FrameMagic)
            {
                var subChunkCount = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(cursor + 6, 2));
                list.Add(new(cursor + 16, chunkSize - 16, subChunkCount));
            }

            cursor += chunkSize;
        }

        return list;
    }
}
