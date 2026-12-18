namespace ArenaRE;

/// <summary>Pure classic lighting math, shade dithering, behind-face tests, palette upload, and fog helpers.</summary>
public static class LevelLightMath
{
    /// <summary>Resolves an 8.8 fixed-point light level into primary/secondary shade rows and dither flag.</summary>
    public static void ShadeAndDither(int lightLevel, out int rowA, out int rowB, out bool dither) =>
        ShadeAndDither(lightLevel, LevelLightConstants.MaxShadeRow, out rowA, out rowB, out dither);

    /// <summary>Resolves an 8.8 fixed-point light level clamped to <c>0..maxRow</c>.</summary>
    public static void ShadeAndDither(int lightLevel, int maxRow, out int rowA, out int rowB, out bool dither)
    {
        var clampedMax = Math.Clamp(maxRow, 0, LevelLightConstants.MaxShadeRow);

        if (lightLevel <= 0)
        {
            rowA = 0;
            rowB = 0;
            dither = false;
            return;
        }

        rowA = Math.Clamp(lightLevel >> 8, 0, clampedMax);
        rowB = Math.Clamp((lightLevel + LevelLightConstants.DitherBias88) >> 8, 0, clampedMax);
        dither = rowA != rowB;
    }

    /// <summary>Computes Arena's 16-bit octagonal distance approximation: <c>max(|dx|, |dy|) + (min(|dx|, |dy|) &gt;&gt; 2)</c>.</summary>
    public static ushort ApproxLightDistance(int firstX, int firstY, int secondX, int secondY)
    {
        var dx = AbsDiff16((ushort)firstX, (ushort)secondX);
        var dy = AbsDiff16((ushort)firstY, (ushort)secondY);
        var major = dx >= dy ? dx : dy;
        var minor = dx >= dy ? dy : dx;
        return (ushort)(major + (minor >> 2));
    }

    /// <summary>Tests whether a point light lies behind a cardinal wall face centered at <c>(faceMidX, faceMidY)</c>.</summary>
    public static bool IsPointBehindFace(int lightX, int lightY, int faceMidX, int faceMidY, int faceSide, bool isDiagonal)
    {
        if (faceSide < 0 || isDiagonal)
            return false;

        var sideCode = (byte)((faceSide & 0x03) << 6);
        var xCode = (short)((ushort)lightX - (ushort)faceMidX) < 0 ? (byte)0x40 : (byte)0xC0;
        var yCode = (short)((ushort)lightY - (ushort)faceMidY) < 0 ? (byte)0x80 : (byte)0x00;
        return xCode == sideCode || yCode == sideCode;
    }

    /// <summary>Builds an expanded 15-row <see cref="LightTable"/> with default clear dark fill color.</summary>
    public static LightTable BuildLightTable(ReadOnlySpan<byte> rawLightData) =>
        LightTable.Parse(rawLightData, LevelLightConstants.ClearFillColor);

    /// <summary>Builds an expanded 15-row <see cref="LightTable"/> with explicit <paramref name="darkFillColor"/>.</summary>
    public static LightTable BuildLightTable(ReadOnlySpan<byte> rawLightData, byte darkFillColor) =>
        LightTable.Parse(rawLightData, darkFillColor);

    /// <summary>Fills a clipped rectangle in <paramref name="fb"/> with palette index <paramref name="color"/>.</summary>
    public static void FillRect(ClassicFramebuffer fb, int x, int y, int width, int height, byte color)
    {
        if (width <= 0 || height <= 0)
            return;

        var startX = Math.Max(0, x);
        var startY = Math.Max(0, y);
        var endX = Math.Min(ClassicFramebuffer.Width, x + width);
        var endY = Math.Min(ClassicFramebuffer.Height, y + height);

        if (startX >= endX || startY >= endY)
            return;

        var pixels = fb.Pixels;
        var len = endX - startX;

        for (var row = startY; row < endY; row++)
            pixels.Slice(row * ClassicFramebuffer.Width + startX, len).Fill(color);
    }

    /// <summary>Uploads consecutive 6-bit RGB triplets into <paramref name="fb"/>'s VGA DAC.</summary>
    public static void WriteVgaPalette(ClassicFramebuffer fb, int startIndex, int entryCount, ReadOnlySpan<byte> rgb6)
    {
        var count = Math.Min(entryCount, rgb6.Length / 3);

        for (var i = 0; i < count; i++)
        {
            var idx = (startIndex + i) & 0xFF;
            var off = i * 3;
            fb.SetPaletteEntryRgb6(idx, rgb6[off], rgb6[off + 1], rgb6[off + 2]);
        }
    }

    /// <summary>Rotates a fixed-point fog ray corner vector in the XZ plane using classic 512-entry trig tables.</summary>
    public static (short X, short Z) RotateXZ(ReadOnlySpan<short> sinTable, ReadOnlySpan<short> cosTable, int angle, short x, short z)
    {
        var idx = angle & 0x01FF;
        var s = sinTable[idx];
        var c = cosTable[idx];
        var x2 = (short)(x << 1);
        var z2 = (short)(z << 1);
        var negS = s == short.MinValue ? short.MaxValue : (short)-s;
        var rx = (short)(((x2 * c) >> 16) + ((z2 * negS) >> 16));
        var rz = (short)(((z2 * c) >> 16) + ((x2 * s) >> 16));
        return (rx, rz);
    }

    /// <summary>Interpolates a 16-bit wrapping fog raycast corner coordinate across rows.</summary>
    public static ushort InterpFogEdge(ushort topVal, ushort botVal, int rowIdx, int rowDenom)
    {
        var diff = (short)(botVal - topVal);
        var q = (diff * rowIdx) / rowDenom;
        return (ushort)((ushort)q + topVal);
    }

    /// <summary>Computes wrapping 16-bit absolute difference between two unsigned coordinates.</summary>
    public static ushort AbsDiff16(ushort a, ushort b)
    {
        var diff = (short)(a - b);
        return diff < 0 ? (ushort)(0 - (ushort)diff) : (ushort)diff;
    }
}
