namespace ArenaRE;

/// <summary>Decoded Arena .IMG indexed-color graphic with optional embedded VGA palette.</summary>
public class ImgGraphic(
    Vec2i offset,
    Vec2i size,
    ushort flags,
    byte[] pixels,
    ArenaPalette? palette)
{
    public const int HeaderSize = 12;
    public const ushort FlagRle1 = 0x0001;
    public const ushort FlagRle2 = 0x0002;
    public const ushort FlagLzss = 0x0004;
    public const ushort FlagLzhuf = 0x0008;
    public const ushort FlagHasPalette = 0x0100;
    public const ushort FlagTransparent = 0x0800;

    /// <summary>Gets the screen-space origin stored in the image header.</summary>
    public Vec2i Offset => offset;
    /// <summary>Gets the pixel dimensions of the image.</summary>
    public Vec2i Size => size;
    /// <summary>Gets the raw header flag bits.</summary>
    public ushort Flags => flags;
    /// <summary>Gets whether pixel index 0 is treated as transparent.</summary>
    public bool IsTransparent => (flags & FlagTransparent) != 0;
    /// <summary>Gets the decoded 8-bit indexed pixel buffer (width * height bytes).</summary>
    public ReadOnlySpan<byte> Pixels => pixels;
    /// <summary>Gets the optional embedded 256-color palette.</summary>
    public ArenaPalette? Palette => palette;

    /// <summary>Parses a headered or known-size raw .IMG byte stream.</summary>
    public static ImgGraphic Parse(ReadOnlySpan<byte> data)
    {
        if (TryParseHeadered(data, out var graphic, out _))
            return graphic;

        return ParseRawByLength(data);
    }

    /// <summary>Parses a headerless raw .IMG using explicit pixel dimensions.</summary>
    public static ImgGraphic ParseRaw(ReadOnlySpan<byte> data, Vec2i size)
    {
        var pixelCount = size.X * size.Y;

        if (pixelCount <= 0 || data.Length < pixelCount)
            throw new InvalidDataException($"Raw .IMG ({data.Length} bytes) too small for {size.X}x{size.Y}.");

        var pixels = data[..pixelCount].ToArray();
        ArenaPalette? palette = data.Length == pixelCount + ArenaPalette.RawByteCount
            ? ArenaPalette.FromRgb6(data.Slice(pixelCount, ArenaPalette.RawByteCount))
            : null;
        return new(Vec2i.Zero, size, 0, pixels, palette);
    }

    /// <summary>Attempts to parse a standard 12-byte headered .IMG starting at byte 0 of <paramref name="data"/>.</summary>
    public static bool TryParseHeadered(ReadOnlySpan<byte> data, [NotNullWhen(true)] out ImgGraphic? graphic, out int bytesConsumed)
    {
        graphic = null;
        bytesConsumed = 0;

        if (data.Length < HeaderSize)
            return false;

        var x = BinaryPrimitives.ReadInt16LittleEndian(data.Slice(0, 2));
        var y = BinaryPrimitives.ReadInt16LittleEndian(data.Slice(2, 2));
        var width = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(4, 2));
        var height = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(6, 2));
        var flags = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(8, 2));
        var payloadLen = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(10, 2));

        if (!IsValidHeader(x, y, width, height, flags, payloadLen, data.Length))
            return false;

        var pixelCount = width * height;
        var hasPalette = (flags & FlagHasPalette) != 0;
        var payloadSpan = data.Slice(HeaderSize, payloadLen);
        var pixels = DecodePixels(payloadSpan, width, height, flags, pixelCount);
        ArenaPalette? palette = null;
        var endOffset = HeaderSize + payloadLen;

        if (hasPalette && endOffset + ArenaPalette.RawByteCount <= data.Length)
        {
            palette = ArenaPalette.FromRgb6(data.Slice(endOffset, ArenaPalette.RawByteCount));
            endOffset += ArenaPalette.RawByteCount;
        }

        graphic = new(new(x, y), new(width, height), flags, pixels, palette);
        bytesConsumed = endOffset;
        return true;
    }

    private static bool IsValidHeader(short x, short y, ushort width, ushort height, ushort flags, ushort payloadLen, int totalLen)
    {
        if (width == 0 || height == 0 || width > 320 || height > 200)
            return false;

        if (x < -320 || x > 320 || y < -200 || y > 200)
            return false;

        if ((flags & ~0x090F) != 0)
            return false;

        var required = HeaderSize + payloadLen + ((flags & FlagHasPalette) != 0 ? ArenaPalette.RawByteCount : 0);

        if (required > totalLen)
            return false;

        var isUncompressed = (flags & 0x000F) == 0;

        if (isUncompressed && payloadLen != width * height)
            return false;

        return true;
    }

    private static byte[] DecodePixels(ReadOnlySpan<byte> payload, int width, int height, ushort flags, int pixelCount)
    {
        if ((flags & FlagRle1) != 0)
        {
            var dst = new byte[pixelCount];
            RleCodec.DecompressType1(payload, dst);
            return dst;
        }

        if ((flags & FlagRle2) != 0)
        {
            var dst = new byte[pixelCount];
            RleCodec.DecompressType2(payload, width, height, dst);
            return dst;
        }

        if ((flags & FlagLzhuf) != 0)
        {
            var decoded = LzhufCodec.Decompress(payload);

            if (decoded.Length == pixelCount)
                return decoded;

            var resized = new byte[pixelCount];
            decoded.AsSpan(0, Math.Min(decoded.Length, pixelCount)).CopyTo(resized);
            return resized;
        }

        if ((flags & FlagLzss) != 0)
        {
            var dst = new byte[pixelCount];
            LzssCodec.Decompress(payload, dst);
            return dst;
        }

        var raw = new byte[pixelCount];
        payload[..Math.Min(payload.Length, pixelCount)].CopyTo(raw);
        return raw;
    }

    private static ImgGraphic ParseRawByLength(ReadOnlySpan<byte> data)
    {
        var size = InferRawDimensions(data.Length);

        if (size.X <= 0)
            throw new InvalidDataException($"Unrecognized raw .IMG layout ({data.Length} bytes).");

        return ParseRaw(data, size);
    }

    private static Vec2i InferRawDimensions(int length) => length switch
    {
        64000 or 64000 + ArenaPalette.RawByteCount => new(320, 200),
        4096 or 4096 + ArenaPalette.RawByteCount => new(64, 64),
        320 * 147 => new(320, 147),
        320 * 100 => new(320, 100),
        320 * 77 => new(320, 77),
        320 * 53 => new(320, 53),
        320 * 36 => new(320, 36),
        289 * 7 => new(289, 7),
        32 * 34 => new(32, 34),
        8 * 100 => new(8, 100),
        25 * 19 => new(25, 19),
        16 * 16 => new(16, 16),
        16 * 11 => new(16, 11),
        8 * 16 => new(8, 16),
        14 * 8 => new(14, 8),
        9 * 10 => new(9, 10),
        8 * 8 => new(8, 8),
        _ => Vec2i.Zero,
    };
}
