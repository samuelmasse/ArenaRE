namespace ArenaRE;

/// <summary>Horizontal textured, shaded, dithered, translucent, and solid scanline fills for convex polygons.</summary>
public static class LevelPolyScanlineDrawer
{
    /// <summary>Draws a single horizontal polygon scanline across <paramref name="xStart"/>..<paramref name="xEnd"/>.</summary>
    public static bool DrawScanline(
        Span<byte> fbPixels,
        in RasterViewportBounds viewport,
        int y,
        int xStart,
        int xEnd,
        ushort uStart,
        ushort vStart,
        ushort uEnd,
        ushort vEnd,
        ReadOnlySpan<byte> texture64x64,
        in PolyDrawOptions options)
    {
        var spanWidth = xEnd - xStart;

        if (spanWidth < 0)
            return true;

        if (options.ShadingMode == PolyShadingMode.Solid)
        {
            var lo = Math.Max(viewport.ClipLeft, xStart);
            var hi = Math.Min(viewport.ClipRight, xEnd);

            if (lo <= hi)
                fbPixels.Slice(y * LevelRasterConstants.ScreenStride + lo, hi - lo + 1).Fill(options.SolidColor);

            return true;
        }

        ushort spanDu = 0;
        ushort spanDv = 0;

        if (spanWidth != 0 && !TryComputeSpanUvSteps(uStart, vStart, uEnd, vEnd, spanWidth, out spanDu, out spanDv))
            return false;

        var dst = y * LevelRasterConstants.ScreenStride + xStart;
        var count = spanWidth + 1;

        if (options.ShadingMode == PolyShadingMode.Unshaded || options.LightTable == null)
        {
            DrawUnshadedScanline(fbPixels, dst, count, uStart, vStart, spanDu, spanDv, texture64x64, in options);
            return true;
        }

        DrawLitScanline(fbPixels, y, xStart, dst, count, uStart, vStart, spanDu, spanDv, texture64x64, in options);
        return true;
    }

    private static void DrawUnshadedScanline(
        Span<byte> fbPixels,
        int dst,
        int count,
        ushort curU,
        ushort curV,
        ushort spanDu,
        ushort spanDv,
        ReadOnlySpan<byte> texture64x64,
        in PolyDrawOptions options)
    {
        var vMask = options.TextureVRowMask;

        for (var i = 0; i < count; i++)
        {
            var texOff = ((((curU >> 8) & 0x3F) << 6) | (((curV & vMask) >> 6) & 0x3F))
                & (LevelRasterConstants.TexturePixelCount - 1);
            var texel = texture64x64[texOff];
            var fbIdx = dst + i;

            if ((!options.TransparentZero || texel != 0) && (uint)fbIdx < (uint)fbPixels.Length)
                fbPixels[fbIdx] = texel;

            curU = (ushort)(curU + spanDu);
            curV = (ushort)(curV + spanDv);
        }
    }

    private static void DrawLitScanline(
        Span<byte> fbPixels,
        int y,
        int xStart,
        int dst,
        int count,
        ushort curU,
        ushort curV,
        ushort spanDu,
        ushort spanDv,
        ReadOnlySpan<byte> texture64x64,
        in PolyDrawOptions options)
    {
        var lut = options.LightTable!.Entries;
        var maxRow = options.LightTable.RowCount - 1;
        var rowAOff = Math.Clamp(options.ShadeRowA, 0, maxRow) * LightTable.Columns;
        var rowBOff = options.ShadingMode == PolyShadingMode.Dithered
            ? Math.Clamp(options.ShadeRowB, 0, maxRow) * LightTable.Columns
            : rowAOff;

        if (options.ShadingMode == PolyShadingMode.Translucent)
        {
            DrawTranslucentScanline(
                fbPixels, y, xStart, dst, count, curU, curV, spanDu, spanDv, texture64x64, lut, rowAOff, rowBOff, in options);
            return;
        }

        var dither = options.ShadingMode == PolyShadingMode.Dithered && rowAOff != rowBOff;
        var vMask = options.TextureVRowMask;

        for (var i = 0; i < count; i++)
        {
            var texOff = ((((curU >> 8) & 0x3F) << 6) | (((curV & vMask) >> 6) & 0x3F))
                & (LevelRasterConstants.TexturePixelCount - 1);
            var texel = texture64x64[texOff];
            var fbIdx = dst + i;

            if ((!options.TransparentZero || texel != 0) && (uint)fbIdx < (uint)fbPixels.Length)
            {
                var shadeOff = dither && (((xStart + i) ^ y) & 1) != 0 ? rowBOff : rowAOff;
                fbPixels[fbIdx] = lut[shadeOff + texel];
            }

            curU = (ushort)(curU + spanDu);
            curV = (ushort)(curV + spanDv);
        }
    }

    private static void DrawTranslucentScanline(
        Span<byte> fbPixels,
        int y,
        int xStart,
        int dst,
        int count,
        ushort curU,
        ushort curV,
        ushort spanDu,
        ushort spanDv,
        ReadOnlySpan<byte> texture64x64,
        ReadOnlySpan<byte> lut,
        int rowAOff,
        int rowBOff,
        in PolyDrawOptions options)
    {
        var vMask = options.TextureVRowMask;
        var hasTexture = !texture64x64.IsEmpty;

        for (var i = 0; i < count; i++)
        {
            var draw = true;

            if (hasTexture)
            {
                var texOff = ((((curU >> 8) & 0x3F) << 6) | (((curV & vMask) >> 6) & 0x3F))
                    & (LevelRasterConstants.TexturePixelCount - 1);
                draw = !options.TransparentZero || texture64x64[texOff] != 0;
                curU = (ushort)(curU + spanDu);
                curV = (ushort)(curV + spanDv);
            }

            var fbIdx = dst + i;

            if (draw && (uint)fbIdx < (uint)fbPixels.Length)
            {
                var shadeOff = (((xStart + i) ^ y) & 1) == 0 ? rowAOff : rowBOff;
                fbPixels[fbIdx] = lut[shadeOff + fbPixels[fbIdx]];
            }
        }
    }

    private static bool TryComputeSpanUvSteps(
        ushort uStart,
        ushort vStart,
        ushort uEnd,
        ushort vEnd,
        int spanWidth,
        out ushort spanDu,
        out ushort spanDv)
    {
        var uDiff = (short)(uEnd - uStart);
        var vDiff = (short)(vEnd - vStart);

        if (!LevelRasterMath.TrySignedDiv16(uDiff, (short)spanWidth, out var du)
            || !LevelRasterMath.TrySignedDiv16(vDiff, (short)spanWidth, out var dv))
        {
            spanDu = 0;
            spanDv = 0;
            return false;
        }

        spanDu = (ushort)du;
        spanDv = (ushort)dv;
        return true;
    }
}
