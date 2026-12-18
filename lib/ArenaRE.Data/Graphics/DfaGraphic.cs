namespace ArenaRE;

/// <summary>Decoded .DFA animated sprite (RLE keyframe 0 plus delta patch frames).</summary>
public class DfaGraphic(Vec2i offset, Vec2i size, IReadOnlyList<byte[]> frames)
{
    private const int HeaderBytes = 10;

    /// <summary>Gets the sprite screen offset.</summary>
    public Vec2i Offset => offset;
    /// <summary>Gets the pixel dimensions of each frame.</summary>
    public Vec2i Size => size;
    /// <summary>Gets all decoded frames as 8-bit indexed pixel buffers.</summary>
    public IReadOnlyList<byte[]> Frames => frames;

    /// <summary>Parses a .DFA sprite file into fully reconstructed animation frames.</summary>
    public static DfaGraphic Parse(ReadOnlySpan<byte> data)
    {
        if (!TryParse(data, out var graphic, out var error) || graphic == null)
            throw new InvalidDataException(error);

        return graphic;
    }

    /// <summary>Attempts to parse a .DFA sprite file without throwing on malformed input.</summary>
    public static bool TryParse(ReadOnlySpan<byte> data, out DfaGraphic? graphic) =>
        TryParse(data, out graphic, out _);

    private static bool TryParse(ReadOnlySpan<byte> data, out DfaGraphic? graphic, out string error)
    {
        graphic = null;

        if (data.Length < HeaderBytes + 2)
        {
            error = $"Truncated .DFA header ({data.Length} bytes).";
            return false;
        }

        var frameCount = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(0, 2));
        var x = BinaryPrimitives.ReadInt16LittleEndian(data.Slice(2, 2));
        var y = BinaryPrimitives.ReadInt16LittleEndian(data.Slice(4, 2));
        var width = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(6, 2));
        var height = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(8, 2));

        if (frameCount == 0 || width == 0 || height == 0)
        {
            error = $"Invalid .DFA header: frames={frameCount}, size={width}x{height}.";
            return false;
        }

        var pixelCount = width * height;
        var cursor = HeaderBytes;
        var baseChunkLen = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(cursor, 2));
        cursor += 2;

        if (cursor + baseChunkLen > data.Length)
        {
            error = "Truncated .DFA base keyframe payload.";
            return false;
        }

        var baseFrame = new byte[pixelCount];
        RleCodec.DecompressCountedSource(data.Slice(cursor, baseChunkLen), baseFrame);
        cursor += baseChunkLen;

        if (!TryDecodeDeltaFrames(data, cursor, frameCount, pixelCount, baseFrame, out var frames, out error))
            return false;

        graphic = new(new(x, y), new(width, height), frames);
        error = string.Empty;
        return true;
    }

    private static bool TryDecodeDeltaFrames(
        ReadOnlySpan<byte> data,
        int cursor,
        int frameCount,
        int pixelCount,
        byte[] baseFrame,
        out List<byte[]> frames,
        out string error)
    {
        frames = [baseFrame];

        for (var i = 1; i < frameCount; i++)
        {
            if (cursor + 2 > data.Length)
            {
                error = $"Truncated .DFA delta frame {i}.";
                return false;
            }

            var deltaLen = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(cursor, 2));
            cursor += 2;

            if (cursor + deltaLen > data.Length)
            {
                error = $"Truncated .DFA delta frame {i} payload.";
                return false;
            }

            var nextFrame = new byte[pixelCount];
            baseFrame.CopyTo(nextFrame, 0);
            ApplyDelta(data.Slice(cursor, deltaLen), nextFrame);
            frames.Add(nextFrame);
            cursor += deltaLen;
        }

        error = string.Empty;
        return true;
    }

    private static void ApplyDelta(ReadOnlySpan<byte> deltaChunk, Span<byte> destination)
    {
        if (deltaChunk.Length < 2)
            return;

        var patchCount = BinaryPrimitives.ReadUInt16LittleEndian(deltaChunk[..2]);
        var pos = 2;

        for (var p = 0; p < patchCount; p++)
        {
            if (pos + 4 > deltaChunk.Length)
                break;

            var dstOffset = BinaryPrimitives.ReadUInt16LittleEndian(deltaChunk.Slice(pos, 2));
            var spanLen = BinaryPrimitives.ReadUInt16LittleEndian(deltaChunk.Slice(pos + 2, 2));
            pos += 4;

            if (pos + spanLen > deltaChunk.Length)
                break;

            var avail = Math.Min(spanLen, Math.Max(0, destination.Length - dstOffset));

            if (avail > 0)
                deltaChunk.Slice(pos, avail).CopyTo(destination.Slice(dstOffset, avail));

            pos += spanLen;
        }
    }
}
