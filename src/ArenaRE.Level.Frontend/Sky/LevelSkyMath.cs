namespace ArenaRE;

/// <summary>Pure fixed-point heading, trig scaling, asset naming, and clipped transparent blit helpers for sky rendering.</summary>
public static class LevelSkyMath
{
    /// <summary>Computes the 0..511 compass heading from <c>(fromX, fromY)</c> to <c>(toX, toY)</c>.</summary>
    public static ushort ComputeHeading(ushort fromX, ushort fromY, ushort toX, ushort toY)
    {
        var signedDx = (short)(toX - fromX);
        var signedDy = (short)(toY - fromY);
        ushort quadrantFlags = 0;
        var absDx = (ushort)signedDx;

        if (signedDx < 0)
        {
            quadrantFlags |= 1;
            absDx = (ushort)(0u - absDx);
        }

        var absDy = (ushort)signedDy;

        if (signedDy < 0)
        {
            quadrantFlags |= 2;
            absDy = (ushort)(0u - absDy);
        }

        ushort angle;

        if (absDx <= absDy)
        {
            var denom = absDy == 0 ? (ushort)1 : absDy;
            angle = (ushort)((absDx * 64u) / denom);
        }
        else
        {
            var denom = absDx == 0 ? (ushort)1 : absDx;
            angle = (ushort)(0x007Fu - ((absDy * 64u) / denom));
        }

        if ((quadrantFlags & 2) != 0)
            angle = (ushort)(0x00FFu - angle);

        if ((quadrantFlags & 1) != 0)
            angle = (ushort)(0x01FFu - angle);

        return angle;
    }

    /// <summary>Returns the high 16 bits of the signed 16x16 product of <paramref name="lhs"/> and <paramref name="rhs"/>.</summary>
    public static ushort SignedMulHi(ushort lhs, ushort rhs) => (ushort)((uint)((short)lhs * (short)rhs) >> 16);

    /// <summary>Returns the low 16 bits of the signed 16x16 product of <paramref name="lhs"/> and <paramref name="rhs"/>.</summary>
    public static ushort SignedMulLo(ushort lhs, ushort rhs) => (ushort)((uint)((short)lhs * (short)rhs) & 0xFFFFu);

    /// <summary>Negates a Q15 trig value with saturation at <c>0x8000 -&gt; 0x7FFF</c>.</summary>
    public static ushort NegateTrigSat(ushort value) => value == 0x8000 ? (ushort)0x7FFF : (ushort)(0u - value);

    /// <summary>Computes <c>(value * scale) / divisor</c> in signed 16-bit range, returning false on zero or overflow.</summary>
    public static bool TrySignedScaleDivide(ushort value, ushort scale, ushort divisor, out ushort quotient)
    {
        int denom = (short)divisor;

        if (denom == 0)
        {
            quotient = 0;
            return false;
        }

        var quot = ((short)value * (short)scale) / denom;

        if (quot is < short.MinValue or > short.MaxValue)
        {
            quotient = 0;
            return false;
        }

        quotient = (ushort)(short)quot;
        return true;
    }

    /// <summary>Rolls a signed coordinate magnitude in <c>±[0x0800..0x17FF]</c> for procedural star placement.</summary>
    public static ushort RollStarCoordinate(ArenaRng rng, byte signMask)
    {
        var mag = (ushort)((rng.Next() & 0x0FFFu) + 0x0800u);
        return ((byte)(mag & 0xFFu) & signMask) != 0 ? (ushort)(0u - mag) : mag;
    }

    /// <summary>Substitutes a 1- or 2-digit variant number into a catalog sky asset template.</summary>
    public static string FormatNumberedAssetName(string template, int digitOffset, int variantCount, int variant)
    {
        var chars = template.ToCharArray();

        if (variantCount < 10)
        {
            if ((uint)digitOffset < (uint)chars.Length)
                chars[digitOffset] = (char)('0' + (variant % 10));
        }
        else
        {
            if ((uint)digitOffset < (uint)chars.Length)
                chars[digitOffset] = (char)('0' + (variant / 10));

            if ((uint)(digitOffset + 1) < (uint)chars.Length)
                chars[digitOffset + 1] = (char)('0' + (variant % 10));
        }

        return new(chars);
    }

    /// <summary>Substitutes a single digit character into a catalog asset template at <paramref name="digitOffset"/>.</summary>
    public static string SubstituteSingleDigit(string template, int digitOffset, char digit)
    {
        var chars = template.ToCharArray();

        if ((uint)digitOffset < (uint)chars.Length)
            chars[digitOffset] = digit;

        return new(chars);
    }

    /// <summary>Fills a screen-clamped solid sky rectangle with palette index <paramref name="color"/>.</summary>
    public static void FillSkyRect(ClassicFramebuffer fb, int x, int y, int width, int height, byte color)
    {
        var startX = Math.Clamp(x, 0, LevelSkyConstants.ScreenWidth);
        var startY = Math.Clamp(y, 0, ClassicFramebuffer.Height);
        var endX = Math.Clamp(x + width, startX, LevelSkyConstants.ScreenWidth);
        var endY = Math.Clamp(y + height, startY, ClassicFramebuffer.Height);
        var spanW = endX - startX;

        if (spanW <= 0 || startY >= endY)
            return;

        var pixels = fb.Pixels;

        for (var row = startY; row < endY; row++)
            pixels.Slice(row * LevelSkyConstants.ScreenWidth + startX, spanW).Fill(color);
    }

    /// <summary>Blits an 8-bit indexed sprite with inclusive clip bounds, zero-skip transparency, and optional light shading.</summary>
    public static bool BlitClippedTransparent(
        ClassicFramebuffer fb,
        int dstX,
        int dstY,
        int width,
        int height,
        ReadOnlySpan<byte> src,
        int clipLeft,
        int clipTop,
        int clipRight,
        int clipBottom,
        LightTable? lightTable,
        int shadeRow)
    {
        if (width <= 0 || height <= 0 || src.Length < width * height)
            return false;

        if (!TryClipBlitBounds(
                dstX,
                dstY,
                width,
                height,
                clipLeft,
                clipTop,
                clipRight,
                clipBottom,
                out var curX,
                out var curY,
                out var curWidth,
                out var curHeight,
                out var srcOff,
                out var rowSkip))
            return curWidth == 0 || curHeight == 0;

        var fbPixels = fb.Pixels;
        var dstRowOff = curY * LevelSkyConstants.ScreenWidth + curX;
        var useLight = lightTable != null && shadeRow >= 0 && shadeRow < lightTable.RowCount;

        for (var row = 0; row < curHeight; row++)
        {
            var dstColOff = dstRowOff;

            for (var col = 0; col < curWidth; col++)
            {
                var px = src[srcOff++];

                if (useLight)
                    px = lightTable!.Shade(shadeRow, px);

                if (px != 0)
                    fbPixels[dstColOff] = px;

                dstColOff++;
            }

            srcOff += rowSkip;
            dstRowOff += LevelSkyConstants.ScreenWidth;
        }

        return true;
    }

    private static bool TryClipBlitBounds(
        int dstX,
        int dstY,
        int width,
        int height,
        int clipLeft,
        int clipTop,
        int clipRight,
        int clipBottom,
        out int curX,
        out int curY,
        out int curWidth,
        out int curHeight,
        out int srcOff,
        out int rowSkip)
    {
        var cLeft = Math.Clamp(clipLeft, 0, LevelSkyConstants.DefaultClipRight);
        var cTop = Math.Clamp(clipTop, 0, ClassicFramebuffer.Height - 1);
        var cRight = Math.Clamp(clipRight, 0, LevelSkyConstants.DefaultClipRight);
        var cBottom = Math.Clamp(clipBottom, 0, ClassicFramebuffer.Height - 1);
        curX = dstX;
        curY = dstY;
        curWidth = width;
        curHeight = height;
        srcOff = 0;
        rowSkip = 0;

        if (curY < cTop)
        {
            var topTrim = cTop - curY;
            curHeight -= topTrim;
            srcOff += width * topTrim;
            curY = cTop;
        }

        if (curY + curHeight > cBottom)
            curHeight = curHeight - (curY + curHeight - cBottom) + 1;

        if (curX < cLeft)
        {
            var leftTrim = cLeft - curX;
            srcOff += leftTrim;
            curWidth -= leftTrim;
            rowSkip += leftTrim;
            curX = cLeft;
        }

        if (curX + curWidth > cRight)
        {
            var rightTrim = curX + curWidth - cRight;
            curWidth = curWidth - rightTrim + 1;
            rowSkip = rowSkip + rightTrim - 1;
        }

        return curWidth > 0 && curHeight > 0;
    }
}
