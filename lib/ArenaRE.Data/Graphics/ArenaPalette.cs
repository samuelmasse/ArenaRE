namespace ArenaRE;

/// <summary>256-entry 6-bit VGA DAC palette (.COL or embedded .IMG palette) with RGBA8 conversion.</summary>
public class ArenaPalette
{
    public const int ColorCount = 256;
    public const int RawByteCount = ColorCount * 3;
    public const int HeaderedColByteCount = RawByteCount + 8;

    private readonly byte[] rgb6;

    /// <summary>Gets the raw 768-byte 6-bit VGA RGB triplet buffer (values 0..63).</summary>
    public ReadOnlySpan<byte> Rgb6 => rgb6;

    private ArenaPalette(byte[] rgb6) => this.rgb6 = rgb6;

    /// <summary>Parses a .COL file (either 776-byte 8-bit headered or 768-byte raw 6-bit VGA).</summary>
    public static ArenaPalette ParseCol(ReadOnlySpan<byte> data)
    {
        if (data.Length == RawByteCount)
            return FromRgb6(data);

        if (data.Length >= HeaderedColByteCount)
            return FromRgb8(data.Slice(8, RawByteCount));

        throw new InvalidDataException($"Unsupported .COL palette length {data.Length}.");
    }

    /// <summary>Creates a palette from 768 bytes of 6-bit VGA RGB components (0..63).</summary>
    public static ArenaPalette FromRgb6(ReadOnlySpan<byte> data)
    {
        if (data.Length < RawByteCount)
            throw new InvalidDataException($"6-bit VGA palette requires {RawByteCount} bytes, got {data.Length}.");

        var buffer = new byte[RawByteCount];

        for (var i = 0; i < RawByteCount; i++)
            buffer[i] = (byte)(data[i] & 0x3F);

        return new(buffer);
    }

    /// <summary>Creates a palette from 768 bytes of 8-bit RGB components shifted to 6-bit VGA precision.</summary>
    public static ArenaPalette FromRgb8(ReadOnlySpan<byte> data)
    {
        if (data.Length < RawByteCount)
            throw new InvalidDataException($"8-bit RGB palette requires {RawByteCount} bytes, got {data.Length}.");

        var buffer = new byte[RawByteCount];

        for (var i = 0; i < RawByteCount; i++)
            buffer[i] = (byte)(data[i] >> 2);

        return new(buffer);
    }

    /// <summary>Expands a 6-bit VGA DAC channel (0..63) to 8-bit sRGB (0..255).</summary>
    public static byte Expand6To8(byte channel6)
    {
        var clamped = channel6 & 0x3F;
        return (byte)((clamped << 2) | (clamped >> 4));
    }

    /// <summary>Converts all 256 palette entries into packed RGBA8 bytes (1024 bytes total).</summary>
    public void WriteRgba8(Span<byte> destination)
    {
        for (var i = 0; i < ColorCount; i++)
        {
            var src = i * 3;
            var dst = i * 4;
            destination[dst] = Expand6To8(rgb6[src]);
            destination[dst + 1] = Expand6To8(rgb6[src + 1]);
            destination[dst + 2] = Expand6To8(rgb6[src + 2]);
            destination[dst + 3] = 255;
        }
    }

    /// <summary>Allocates and returns the 1024-byte RGBA8 expansion of this palette.</summary>
    public byte[] ToRgba8()
    {
        var rgba = new byte[ColorCount * 4];
        WriteRgba8(rgba);
        return rgba;
    }
}
