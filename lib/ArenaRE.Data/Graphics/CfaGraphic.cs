namespace ArenaRE;

/// <summary>Decoded .CFA animated compressed sprite (RLE frames + packed bit depth + palette remap).</summary>
public class CfaGraphic(
    Vec2i size,
    int bitsPerPixel,
    byte[] colorMap,
    IReadOnlyList<byte[]> frames)
{
    private const int HeaderBytes = 0x4C;

    /// <summary>Gets the uncompressed pixel dimensions of each frame.</summary>
    public Vec2i Size => size;
    /// <summary>Gets the packed bits per pixel stored in the .CFA file (1..8).</summary>
    public int BitsPerPixel => bitsPerPixel;
    /// <summary>Gets the optional local-to-VGA palette remap table (length 1 &lt;&lt; BitsPerPixel for &lt; 8 bpp).</summary>
    public ReadOnlySpan<byte> ColorMap => colorMap;
    /// <summary>Gets all decoded 8-bit indexed pixel frames (width * height bytes each).</summary>
    public IReadOnlyList<byte[]> Frames => frames;

    /// <summary>Parses a .CFA file and unpacks all animation frames to 8-bit VGA palette indices.</summary>
    public static CfaGraphic Parse(ReadOnlySpan<byte> data) => Parse(data, compressed: true);

    /// <summary>Parses a .CFA file with optional type-1 RLE decompression and unpacks all frames to 8-bit VGA indices.</summary>
    public static CfaGraphic Parse(ReadOnlySpan<byte> data, bool compressed)
    {
        if (!TryParse(data, compressed, out var graphic, out var error) || graphic == null)
            throw new InvalidDataException(error);

        return graphic;
    }

    /// <summary>Attempts to parse a .CFA file without throwing on malformed input.</summary>
    public static bool TryParse(ReadOnlySpan<byte> data, out CfaGraphic? graphic) =>
        TryParse(data, compressed: true, out graphic, out _);

    /// <summary>Attempts to parse a .CFA file with optional type-1 RLE decompression without throwing.</summary>
    public static bool TryParse(ReadOnlySpan<byte> data, bool compressed, out CfaGraphic? graphic) =>
        TryParse(data, compressed, out graphic, out _);

    /// <summary>Extracts packed-bit frame slices past <paramref name="startOffset"/> for oversized compressed .CFA frames.</summary>
    public static bool TryExtractPackedFrameSlices(
        ReadOnlySpan<byte> data,
        int startOffset,
        int sliceLength,
        out byte[]?[] slices)
    {
        slices = [];

        if (data.Length < HeaderBytes || startOffset < 0 || sliceLength <= 0)
            return false;

        var width = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(0, 2));
        var height = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(2, 2));
        var rowStride = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(4, 2));
        int bpp = data[10];
        int frameCount = data[11];

        if (width == 0 || height == 0 || frameCount == 0 || bpp == 0 || bpp > 8 || rowStride == 0)
            return false;

        var packedLen = rowStride * height;

        if (packedLen <= startOffset)
            return false;

        var frameOffsets = ReadFrameOffsets(data, frameCount);
        var packedBuf = new byte[packedLen];
        var copyLen = Math.Min(sliceLength, packedLen - startOffset);
        slices = new byte[]?[frameOffsets.Length];

        for (var i = 0; i < frameOffsets.Length; i++)
        {
            var start = frameOffsets[i];

            if (start < HeaderBytes || start >= data.Length)
                continue;

            var end = i + 1 < frameOffsets.Length && frameOffsets[i + 1] > start && frameOffsets[i + 1] <= data.Length
                ? frameOffsets[i + 1]
                : data.Length;
            packedBuf.AsSpan().Clear();
            RleCodec.DecompressType1(data[start..end], packedBuf);
            slices[i] = packedBuf.AsSpan(startOffset, copyLen).ToArray();
        }

        return true;
    }

    private static bool TryParse(ReadOnlySpan<byte> data, bool compressed, out CfaGraphic? graphic, out string error)
    {
        graphic = null;

        if (data.Length < HeaderBytes)
        {
            error = $"Truncated .CFA header ({data.Length} bytes).";
            return false;
        }

        var width = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(0, 2));
        var height = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(2, 2));
        var headerStride = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(4, 2));
        int bpp = data[10];
        int frameCount = data[11];

        if (width == 0 || height == 0 || frameCount == 0 || bpp == 0 || bpp > 8)
        {
            error = $"Invalid .CFA header: size={width}x{height}, bpp={bpp}, frames={frameCount}.";
            return false;
        }

        var rowStride = compressed ? headerStride : ((width * bpp) + 7) >> 3;
        var colorMapLen = bpp < 8 ? 1 << bpp : 0;
        var colorMap = colorMapLen > 0 && HeaderBytes + colorMapLen <= data.Length
            ? data.Slice(HeaderBytes, colorMapLen).ToArray()
            : [];
        var frameOffsets = ReadFrameOffsets(data, frameCount);

        if (!TryUnpackAllFrames(data, frameOffsets, width, height, rowStride, bpp, compressed, colorMap, out var frames, out error))
            return false;

        graphic = new(new(width, height), bpp, colorMap, frames);
        error = string.Empty;
        return true;
    }

    private static int[] ReadFrameOffsets(ReadOnlySpan<byte> data, int frameCount)
    {
        var count = Math.Min(frameCount, 32);
        var offsets = new int[count];

        for (var i = 0; i < count; i++)
            offsets[i] = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(12 + i * 2, 2));

        return offsets;
    }

    private static bool TryUnpackAllFrames(
        ReadOnlySpan<byte> data,
        int[] frameOffsets,
        int width,
        int height,
        int rowStride,
        int bpp,
        bool compressed,
        byte[] colorMap,
        out List<byte[]> frames,
        out string error)
    {
        frames = [];
        var packedBuf = new byte[rowStride * height];

        for (var i = 0; i < frameOffsets.Length; i++)
        {
            var start = frameOffsets[i];

            if (start < HeaderBytes || start >= data.Length)
            {
                error = $"Out-of-range .CFA frame {i} offset {start}.";
                return false;
            }

            var end = i + 1 < frameOffsets.Length && frameOffsets[i + 1] > start && frameOffsets[i + 1] <= data.Length
                ? frameOffsets[i + 1]
                : data.Length;
            packedBuf.AsSpan().Clear();

            if (compressed)
            {
                RleCodec.DecompressType1(data[start..end], packedBuf);
            }
            else
            {
                var rawSlice = data[start..];
                rawSlice[..Math.Min(rawSlice.Length, packedBuf.Length)].CopyTo(packedBuf);
            }

            frames.Add(bpp == 8
                ? UnpackEightBit(packedBuf, width, height, rowStride)
                : DemuxPackedBits(packedBuf, width, height, rowStride, bpp, colorMap));
        }

        error = string.Empty;
        return true;
    }

    private static byte[] UnpackEightBit(ReadOnlySpan<byte> packed, int width, int height, int rowStride)
    {
        var pixels = new byte[width * height];

        for (var row = 0; row < height; row++)
        {
            var srcOff = row * rowStride;
            var copyLen = Math.Min(width, Math.Max(0, packed.Length - srcOff));

            if (copyLen > 0)
                packed.Slice(srcOff, copyLen).CopyTo(pixels.AsSpan(row * width, copyLen));
        }

        return pixels;
    }

    private static byte[] DemuxPackedBits(
        ReadOnlySpan<byte> packed,
        int width,
        int height,
        int rowStride,
        int bpp,
        ReadOnlySpan<byte> colorMap)
    {
        var pixels = new byte[width * height];
        var mask = (1 << bpp) - 1;
        var shiftBase = 16 - bpp;

        for (var row = 0; row < height; row++)
        {
            var rowStart = row * rowStride;
            var dstRow = row * width;

            for (var col = 0; col < width; col++)
            {
                var bitPos = col * bpp;
                var byteIdx = rowStart + (bitPos >> 3);
                var hi = byteIdx < packed.Length ? packed[byteIdx] : (byte)0;
                var lo = byteIdx + 1 < packed.Length ? packed[byteIdx + 1] : (byte)0;
                var word = (hi << 8) | lo;
                var shift = shiftBase - (bitPos & 7);
                var localIdx = (word >> shift) & mask;
                // Transparency is tested on localIdx == 0 before remapping through colorMap.
                pixels[dstRow + col] = localIdx == 0
                    ? (byte)0
                    : (localIdx < colorMap.Length ? colorMap[localIdx] : (byte)localIdx);
            }
        }

        return pixels;
    }
}
