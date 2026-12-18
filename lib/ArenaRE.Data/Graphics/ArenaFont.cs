namespace ArenaRE;

/// <summary>Proportional 1-bit bitmap font (.DAT) decoded from Arena font archives.</summary>
public class ArenaFont(int height, byte[] glyphWidths, ushort[] glyphRows)
{
    public const int FirstGlyphChar = 0x21;
    public const int GlyphCount = 94;
    public const int BitmapDataOffset = 0x5F;

    /// <summary>Gets the line height in pixels.</summary>
    public int Height => height;
    /// <summary>Gets the advance width in pixels for an ASCII space (0x20).</summary>
    public int SpaceWidth => glyphWidths[0] + 1;

    /// <summary>Parses a .DAT bitmap font buffer.</summary>
    public static ArenaFont Parse(ReadOnlySpan<byte> data)
    {
        if (data.Length < BitmapDataOffset)
            throw new InvalidDataException($"Truncated .DAT font ({data.Length} bytes).");

        int height = data[0];

        if (height == 0 || height > 32)
            throw new InvalidDataException($"Invalid .DAT font height {height}.");

        var expectedBytes = BitmapDataOffset + GlyphCount * height * 2;

        if (data.Length < expectedBytes)
            throw new InvalidDataException($"Font data too short: expected {expectedBytes} bytes, got {data.Length}.");

        var widths = data.Slice(1, GlyphCount).ToArray();
        var rows = new ushort[GlyphCount * height];

        for (var i = 0; i < rows.Length; i++)
            rows[i] = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(BitmapDataOffset + i * 2, 2));

        return new(height, widths, rows);
    }

    /// <summary>Returns the pixel advance width of <paramref name="ch"/>.</summary>
    public int GetGlyphWidth(char ch)
    {
        if (ch == ' ')
            return SpaceWidth;

        var index = ch - FirstGlyphChar;

        if (index < 0 || index >= GlyphCount)
            return 0;

        return glyphWidths[index];
    }

    /// <summary>Measures the pixel width of a single line of text.</summary>
    public int MeasureText(ReadOnlySpan<char> text)
    {
        var total = 0;

        for (var i = 0; i < text.Length; i++)
            total += GetGlyphWidth(text[i]);

        return total;
    }

    /// <summary>Returns the 16-bit MSB-first pixel mask for <paramref name="ch"/> at scanline <paramref name="row"/>.</summary>
    public ushort GetGlyphRowMask(char ch, int row)
    {
        var index = ch - FirstGlyphChar;

        if (index < 0 || index >= GlyphCount || row < 0 || row >= height)
            return 0;

        return glyphRows[index * height + row];
    }
}
