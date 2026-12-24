namespace ArenaRE;

/// <summary>Pure translucent billboard sprite row rasterization and DOS floor-plane wrap-read helpers.</summary>
public static class LevelSpriteTranslucentBlit
{
    public const int FullFloorPlaneWords = 128 * 128;

    internal const ushort FloorPlaneSegmentBias = 0xE000;
    internal const int FloorFromLightTableDelta = 0x9020;

    /// <summary>Rasterizes all clipped rows of a translucent scaled billboard sprite.</summary>
    public static void DrawRows(
        Span<byte> fbPixels,
        ReadOnlySpan<byte> srcPixels,
        in SpriteBlitParams p,
        in SpriteClippedBounds bounds,
        int startColOffset,
        bool isZoomedIn,
        ReadOnlySpan<ushort> wrapFloorPlane,
        int wrapBase,
        bool subscreenRelocatedPlanes,
        ReadOnlySpan<byte> lut,
        int lutRows)
    {
        var startFracX = (ushort)(bounds.SrcXStart88 & 0xFFFF);
        var stepX16 = (ushort)(bounds.StepX88 & 0xFFFF);
        var srcY88 = bounds.SrcYStart88;

        for (var dy = bounds.StartY; dy < bounds.EndY; dy++)
        {
            var sy = Math.Clamp(srcY88 >> 8, 0, p.Rect.SrcHeight - 1);
            var srcPos = sy * p.Rect.SrcWidth + startColOffset;
            var dstRowBase = dy * LevelRasterConstants.ScreenStride;

            if (isZoomedIn)
            {
                DrawZoomedRow(
                    fbPixels, srcPixels, wrapFloorPlane, wrapBase, subscreenRelocatedPlanes,
                    dstRowBase, bounds.StartX, bounds.EndX, srcPos, startFracX, stepX16, lut, lutRows, in p);
            }
            else
            {
                DrawShrunkRow(
                    fbPixels, srcPixels, wrapFloorPlane, wrapBase, subscreenRelocatedPlanes,
                    dstRowBase, bounds.StartX, bounds.EndX, srcPos, startFracX, stepX16, lut, lutRows, in p);
            }

            srcY88 += bounds.StepY88;
        }
    }

    private static void DrawZoomedRow(
        Span<byte> fbPixels,
        ReadOnlySpan<byte> srcPixels,
        ReadOnlySpan<ushort> wrapFloorPlane,
        int wrapBase,
        bool subscreenRelocatedPlanes,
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
            var texel = ReadTexel(srcPixels, srcPos, wrapFloorPlane, wrapBase);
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
                {
                    BlendTexel(
                        fbPixels, dstRowBase + dx + r, texel, lut, lutRows, wrapFloorPlane, subscreenRelocatedPlanes, p.Shading);
                }
            }

            dx += runLen;
            srcPos += p.Flags.Mirror ? -1 : 1;
        }
    }

    private static void DrawShrunkRow(
        Span<byte> fbPixels,
        ReadOnlySpan<byte> srcPixels,
        ReadOnlySpan<ushort> wrapFloorPlane,
        int wrapBase,
        bool subscreenRelocatedPlanes,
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
            var texel = ReadTexel(srcPixels, srcPos, wrapFloorPlane, wrapBase);

            if (texel != 0)
            {
                BlendTexel(
                    fbPixels, dstRowBase + dx, texel, lut, lutRows, wrapFloorPlane, subscreenRelocatedPlanes, p.Shading);
            }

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

    private static byte ReadTexel(
        ReadOnlySpan<byte> srcPixels, int srcPos, ReadOnlySpan<ushort> wrapFloorPlane, int wrapBase)
    {
        if ((uint)srcPos < (uint)srcPixels.Length)
            return srcPixels[srcPos];

        if (srcPos < 0 && wrapFloorPlane.Length == FullFloorPlaneWords)
        {
            var wrapByte = wrapBase + srcPos;

            if ((uint)wrapByte < FullFloorPlaneWords * 2u)
            {
                var word = (ushort)(wrapFloorPlane[wrapByte >> 1] + FloorPlaneSegmentBias);
                return (byte)((wrapByte & 1) != 0 ? (word >> 8) : (word & 0xFF));
            }
        }

        return 0;
    }

    private static void BlendTexel(
        Span<byte> fbPixels,
        int dstIdx,
        byte texel,
        ReadOnlySpan<byte> lut,
        int lutRows,
        ReadOnlySpan<ushort> wrapFloorPlane,
        bool subscreenRelocatedPlanes,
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

        if (texel >= lutRows)
        {
            if (!subscreenRelocatedPlanes && wrapFloorPlane.Length == FullFloorPlaneWords)
            {
                var off = (texel << 8) + fbPixels[dstIdx] - FloorFromLightTableDelta;

                if ((uint)off < FullFloorPlaneWords * 2u)
                {
                    var word = (ushort)(wrapFloorPlane[off >> 1] + FloorPlaneSegmentBias);
                    fbPixels[dstIdx] = (byte)((off & 1) != 0 ? (word >> 8) : (word & 0xFF));
                    return;
                }
            }

            fbPixels[dstIdx] = 0;
            return;
        }

        fbPixels[dstIdx] = lut[texel * LightTable.Columns + fbPixels[dstIdx]];
    }
}
