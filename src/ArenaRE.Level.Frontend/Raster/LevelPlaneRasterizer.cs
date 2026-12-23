namespace ArenaRE;

/// <summary>Rasterizes clipped solid rectangles and horizontal textured floor and ceiling plane scanlines.</summary>
[Level]
public class LevelPlaneRasterizer(LevelRasterState state)
{
    /// <summary>Fills a viewport-clipped axis-aligned rectangle with palette index <paramref name="color"/>.</summary>
    public void FillRect(ClassicFramebuffer fb, int x, int y, int width, int height, byte color)
    {
        if (width <= 0 || height <= 0)
            return;

        var startX = Math.Max(state.Viewport.ClipLeft, x);
        var startY = Math.Max(state.Viewport.ClipTop, y);
        var endX = Math.Min(state.Viewport.ClipRight + 1, x + width);
        var endY = Math.Min(state.Viewport.ClipBottom + 1, y + height);

        if (startX >= endX || startY >= endY)
            return;

        var pixels = fb.Pixels;
        var spanLen = endX - startX;

        for (var row = startY; row < endY; row++)
            pixels.Slice(row * LevelRasterConstants.ScreenStride + startX, spanLen).Fill(color);
    }

    /// <summary>Rasterizes one horizontal floor or ceiling scanline with 64x64 UV wrapping and 8-segment shading.</summary>
    public void DrawPlaneScanline(
        ClassicFramebuffer fb, int screenY, ReadOnlySpan<byte> rowMajorTexture64x64,
        int uFixed16, int vFixed16, int duFixed16, int dvFixed16,
        ReadOnlySpan<int> ninePointShadeRows88, LightTable? lightTable, bool fullDaylight, bool isCeiling,
        byte darkFillColor, int nextRowStartShade88, int seg0StartShadeOverride88, LevelTextureBank? textureBank)
    {
        if (screenY < state.Viewport.ClipTop
            || screenY > state.Viewport.ClipBottom
            || rowMajorTexture64x64.Length < LevelRasterConstants.TexturePixelCount)
            return;

        var width = state.Viewport.ClipRight - state.Viewport.ClipLeft + 1;

        if (width <= 0)
            return;

        var dst = screenY * LevelRasterConstants.ScreenStride + state.Viewport.ClipLeft;

        if (fullDaylight || lightTable == null || ninePointShadeRows88.Length < 9)
        {
            DrawUnshadedPlaneScanline(fb.Pixels, dst, width, rowMajorTexture64x64, (uint)uFixed16, (uint)vFixed16, duFixed16, dvFixed16);
            return;
        }

        DrawShadedPlaneScanline(
            fb.Pixels, dst, width, rowMajorTexture64x64, (uint)uFixed16, (uint)vFixed16, duFixed16, dvFixed16,
            ninePointShadeRows88, lightTable, isCeiling, darkFillColor, nextRowStartShade88, seg0StartShadeOverride88, textureBank);
    }

    private static void DrawUnshadedPlaneScanline(
        Span<byte> pixels,
        int dst,
        int width,
        ReadOnlySpan<byte> rowMajorTexture64x64,
        uint curU,
        uint curV,
        int duFixed16,
        int dvFixed16)
    {
        var stepU2 = (uint)duFixed16 << 1;
        var stepV2 = (uint)dvFixed16 << 1;
        var totalPairs = width >> 1;

        for (var p = 0; p < totalPairs; p++)
        {
            curU += stepU2;
            curV += stepV2;
            var tx = (int)(curU >> 16) & (LevelRasterConstants.TextureDim - 1);
            var ty = (int)(curV >> 16) & (LevelRasterConstants.TextureDim - 1);
            var texel = rowMajorTexture64x64[(tx << 6) | ty];
            pixels[dst] = texel;
            pixels[dst + 1] = texel;
            dst += 2;
        }
    }

    private void DrawShadedPlaneScanline(
        Span<byte> pixels, int dst, int width, ReadOnlySpan<byte> rowMajorTexture64x64,
        uint curU, uint curV, int duFixed16, int dvFixed16, ReadOnlySpan<int> ninePointShadeRows88,
        LightTable lightTable, bool isCeiling, byte darkFillColor, int nextRowStartShade88,
        int seg0StartShadeOverride88, LevelTextureBank? textureBank)
    {
        var lut = lightTable.EmsEntries;
        var maxRow = lightTable.RowCount - 1;
        var stepU2 = (uint)duFixed16 << 1;
        var stepV2 = (uint)dvFixed16 << 1;
        var segWidth = width >> 3;
        var pairsPerSeg = segWidth >> 1;
        var lightDivisor = Math.Max(1, (state.Viewport.ClipRight - state.Viewport.ClipLeft) >> 4);
        var darkRow = Math.Min(LevelRasterConstants.DarkFillShadeRow, maxRow);
        var darkStepU = (((uint)duFixed16 & 0xFFFF0000u) | 0xEC00u) * (uint)segWidth;
        var darkStepV = (uint)dvFixed16 * (uint)segWidth;

        for (var seg = 0; seg < 8; seg++)
        {
            var r0Orig = Math.Clamp(ninePointShadeRows88[seg] >> 8, 0, maxRow);
            var r1 = Math.Clamp(ninePointShadeRows88[seg + 1] >> 8, 0, maxRow);
            var origShadeFp = (ushort)((r0Orig << 8) | 0x0010);
            var nextShade = (ushort)((r1 << 8) | 0x0010);
            var shadeStep = (ushort)(short)((short)(nextShade - origShadeFp) / lightDivisor);
            var r0 = seg == 0 && seg0StartShadeOverride88 >= 0
                ? Math.Clamp(seg0StartShadeOverride88 >> 8, 0, maxRow)
                : r0Orig;
            var emsShadeFp = (ushort)(0xF000 | (r0 << 8) | 0x0010);
            var darkCheckNextRow = seg == 7 && nextRowStartShade88 >= 0
                ? Math.Clamp(nextRowStartShade88 >> 8, 0, maxRow)
                : r1;

            if (isCeiling && r0 == darkRow && (r0 == darkCheckNextRow || shadeStep == 0))
            {
                pixels.Slice(dst, segWidth).Fill(darkFillColor);
                dst += segWidth;
                curU += darkStepU;
                curV += darkStepV;
                continue;
            }

            DrawShadedPlaneSegment(
                pixels, rowMajorTexture64x64, lut, maxRow, pairsPerSeg, stepU2, stepV2,
                emsShadeFp, shadeStep, textureBank, ref dst, ref curU, ref curV);
        }
    }

    private static void DrawShadedPlaneSegment(
        Span<byte> pixels, ReadOnlySpan<byte> rowMajorTexture64x64, ReadOnlySpan<byte> lut,
        int maxRow, int pairsPerSeg, uint stepU2, uint stepV2, ushort emsShadeFp, ushort shadeStep,
        LevelTextureBank? textureBank, ref int dst, ref uint curU, ref uint curV)
    {
        for (var p = 0; p < pairsPerSeg; p++)
        {
            curU += stepU2;
            curV += stepV2;
            var tx = (int)(curU >> 16) & (LevelRasterConstants.TextureDim - 1);
            var ty = (int)(curV >> 16) & (LevelRasterConstants.TextureDim - 1);
            var texel = rowMajorTexture64x64[(tx << 6) | ty];
            byte shaded;

            if (emsShadeFp >= 0xF000)
            {
                var shadeRow = Math.Min((emsShadeFp - 0xF000) >> 8, maxRow);
                shaded = lut[shadeRow * LightTable.Columns + texel];
            }
            else shaded = textureBank != null
                ? textureBank.ReadFirstBankTextureByte((emsShadeFp & 0xFF00) | texel)
                : lut[maxRow * LightTable.Columns + texel];

            pixels[dst] = shaded;
            pixels[dst + 1] = shaded;
            dst += 2;
            emsShadeFp = (ushort)(emsShadeFp + shadeStep);
        }
    }
}
