namespace ArenaRE;

/// <summary>Rasterizes scaled 8-bit billboard sprites with shading, translucent blending, and puddle reflections.</summary>
[Level]
public class LevelSpriteRasterizer(LevelRasterState state)
{
    /// <summary>Draws a scaled 8-bit billboard sprite with viewport clipping, shading, translucency, and puddle reflection.</summary>
    public void DrawScaledSprite(ClassicFramebuffer fb, ReadOnlySpan<byte> srcPixels, in SpriteBlitParams p)
    {
        if (p.Rect.SrcWidth <= 0 || p.Rect.SrcHeight <= 0 || p.Rect.DstWidth <= 0 || p.Rect.DstHeight <= 0)
            return;

        if (srcPixels.Length < p.Rect.SrcWidth * p.Rect.SrcHeight)
            return;

        var stepX88 = (p.Rect.SrcWidth << 8) / p.Rect.DstWidth;
        var stepY88 = (p.Rect.SrcHeight << 8) / p.Rect.DstHeight;

        if (stepX88 <= 4 || stepY88 <= 4)
            return;

        if (!TryClipSpriteRect(
                p.Rect,
                stepX88,
                stepY88,
                out var startX,
                out var startY,
                out var endX,
                out var endY,
                out var srcXStart88,
                out var srcYStart88))
            return;

        var lightTable = p.Shading.LightTable;
        var lut = lightTable != null ? lightTable.Entries : [];
        var lutRows = lightTable != null ? lightTable.RowCount : 0;

        if (p.Flags.Translucent && lutRows > 0)
        {
            DrawTranslucentSprite(
                fb.Pixels, srcPixels, in p, startX, startY, endX, endY, srcXStart88, srcYStart88, stepX88, stepY88, lut, lutRows);
        }
        else
        {
            DrawOpaqueSprite(
                fb.Pixels, srcPixels, in p, startX, startY, endX, endY, srcXStart88, srcYStart88, stepX88, stepY88, lut, lutRows);
        }

        if (p.Flags.IsReflectPuddle)
        {
            LevelPuddleReflection.Apply(
                fb, in state.Viewport, p.Rect.ScreenX, p.Rect.ScreenY, p.Rect.DstWidth, p.Rect.DstHeight, state.Viewport.HorizonY);
        }
    }

    private bool TryClipSpriteRect(
        in SpriteBlitRect rect,
        int stepX88,
        int stepY88,
        out int startX,
        out int startY,
        out int endX,
        out int endY,
        out int srcXStart88,
        out int srcYStart88)
    {
        startX = rect.ScreenX;
        startY = rect.ScreenY;
        endX = rect.ScreenX + rect.DstWidth;
        endY = rect.ScreenY + rect.DstHeight;
        srcXStart88 = 0;
        srcYStart88 = 0;

        if (startX < state.Viewport.ClipLeft)
        {
            srcXStart88 = (state.Viewport.ClipLeft - startX) * stepX88;
            startX = state.Viewport.ClipLeft;
        }

        if (startY < state.Viewport.ClipTop)
        {
            srcYStart88 = (state.Viewport.ClipTop - startY) * stepY88;
            startY = state.Viewport.ClipTop;
        }

        var maxEndX = state.Viewport.ClipRight + 1;
        var maxEndY = state.Viewport.ClipBottom + 1;

        if (endX > maxEndX)
            endX = maxEndX;

        if (endY > maxEndY)
            endY = maxEndY;

        return startX < endX && startY < endY;
    }

    private void DrawTranslucentSprite(
        Span<byte> fbPixels,
        ReadOnlySpan<byte> srcPixels,
        in SpriteBlitParams p,
        int startX,
        int startY,
        int endX,
        int endY,
        int srcXStart88,
        int srcYStart88,
        int stepX88,
        int stepY88,
        ReadOnlySpan<byte> lut,
        int lutRows)
    {
        var startFracX = (ushort)(srcXStart88 & 0xFFFF);
        var stepX16 = (ushort)(stepX88 & 0xFFFF);
        var isZoomedIn = (short)stepX16 < 0x0100;
        var startColOffset = 0;

        if (!state.Spans.LastScalerStackPackedBpp)
        {
            startColOffset = startFracX >> 8;

            if (p.Flags.Mirror)
                startColOffset = p.Rect.SrcWidth - 1 - startColOffset;
        }

        var srcY88 = srcYStart88;

        for (var dy = startY; dy < endY; dy++)
        {
            var sy = Math.Clamp(srcY88 >> 8, 0, p.Rect.SrcHeight - 1);
            var srcPos = sy * p.Rect.SrcWidth + startColOffset;
            var dstRowBase = dy * LevelRasterConstants.ScreenStride;

            if (isZoomedIn)
                DrawTranslucentZoomedRow(fbPixels, srcPixels, dstRowBase, startX, endX, srcPos, startFracX, stepX16, lut, lutRows, in p);
            else DrawTranslucentShrunkRow(fbPixels, srcPixels, dstRowBase, startX, endX, srcPos, startFracX, stepX16, lut, lutRows, in p);

            srcY88 += stepY88;
        }
    }

    private static void DrawTranslucentZoomedRow(
        Span<byte> fbPixels,
        ReadOnlySpan<byte> srcPixels,
        int dstRowBase,
        int startX,
        int endX,
        int srcPos,
        ushort fracX,
        ushort stepX16,
        ReadOnlySpan<byte> lut,
        int lutRows,
        in SpriteBlitParams p)
    {
        var dx = startX;

        while (dx < endX)
        {
            var texel = (uint)srcPos < (uint)srcPixels.Length ? srcPixels[srcPos] : (byte)0;
            var runLen = 0;

            while (dx + runLen < endX)
            {
                runLen++;
                var prevHi = (byte)(fracX >> 8);
                fracX = (ushort)(fracX + stepX16);

                if (prevHi != (byte)(fracX >> 8))
                    break;
            }

            if (texel != 0)
            {
                for (var r = 0; r < runLen; r++)
                    BlendTranslucentTexel(fbPixels, dstRowBase + dx + r, texel, lut, lutRows, p.Shading);
            }

            dx += runLen;
            srcPos += p.Flags.Mirror ? -1 : 1;
        }
    }

    private static void DrawTranslucentShrunkRow(
        Span<byte> fbPixels,
        ReadOnlySpan<byte> srcPixels,
        int dstRowBase,
        int startX,
        int endX,
        int srcPos,
        ushort fracX,
        ushort stepX16,
        ReadOnlySpan<byte> lut,
        int lutRows,
        in SpriteBlitParams p)
    {
        var dx = startX;

        while (dx < endX)
        {
            var texel = (uint)srcPos < (uint)srcPixels.Length ? srcPixels[srcPos] : (byte)0;

            if (texel != 0)
                BlendTranslucentTexel(fbPixels, dstRowBase + dx, texel, lut, lutRows, p.Shading);

            dx++;

            if (dx >= endX)
                break;

            var prevHi = (byte)(fracX >> 8);
            fracX = (ushort)(fracX + stepX16);
            var delta = (byte)((byte)(fracX >> 8) - prevHi);
            var signedStep = (sbyte)(p.Flags.Mirror ? (byte)(0 - delta) : delta);
            srcPos += signedStep;
        }
    }

    private void DrawOpaqueSprite(
        Span<byte> fbPixels,
        ReadOnlySpan<byte> srcPixels,
        in SpriteBlitParams p,
        int startX,
        int startY,
        int endX,
        int endY,
        int srcXStart88,
        int srcYStart88,
        int stepX88,
        int stepY88,
        ReadOnlySpan<byte> lut,
        int lutRows)
    {
        state.Spans.LastScalerStackPackedBpp = p.Flags.IsPackedDfa;
        var shadeRowOff = lutRows > 0 ? Math.Clamp(p.Shading.ShadeRow, 0, lutRows - 1) * LightTable.Columns : 0;
        var fullbright = p.Flags.Fullbright || lutRows == 0;
        var srcY88 = srcYStart88;

        for (var dy = startY; dy < endY; dy++)
        {
            var sy = Math.Clamp(srcY88 >> 8, 0, p.Rect.SrcHeight - 1);
            var srcRowBase = sy * p.Rect.SrcWidth;
            var dstRowBase = dy * LevelRasterConstants.ScreenStride;
            var srcX88 = srcXStart88;

            for (var dx = startX; dx < endX; dx++)
            {
                var sx = Math.Clamp(srcX88 >> 8, 0, p.Rect.SrcWidth - 1);

                if (p.Flags.Mirror)
                    sx = (p.Rect.SrcWidth - 1) - sx;

                var texel = srcPixels[srcRowBase + sx];

                if (texel != 0)
                    fbPixels[dstRowBase + dx] = fullbright ? texel : lut[shadeRowOff + texel];

                srcX88 += stepX88;
            }

            srcY88 += stepY88;
        }
    }

    private static void BlendTranslucentTexel(
        Span<byte> fbPixels,
        int dstIdx,
        byte texel,
        ReadOnlySpan<byte> lut,
        int lutRows,
        in SpriteBlitShading shading)
    {
        if (texel == 14 && shading.TranslucentRemapPrimary != 0)
        {
            fbPixels[dstIdx] = shading.TranslucentRemapPrimary;
            return;
        }

        if (texel == 15)
        {
            fbPixels[dstIdx] = shading.TranslucentRemapSecondary != 0
                ? shading.TranslucentRemapSecondary
                : ((fbPixels[dstIdx] & 1) != 0 ? shading.TranslucentRow15OddByte : (byte)0);
            return;
        }

        var rowIdx = Math.Clamp((int)texel, 0, lutRows - 1);
        fbPixels[dstIdx] = lut[rowIdx * LightTable.Columns + fbPixels[dstIdx]];
    }
}
