namespace ArenaRE;

/// <summary>Rasterizes scaled 8-bit billboard sprites with shading, translucent blending, and puddle reflections.</summary>
[Level]
public class LevelSpriteRasterizer(LevelRasterState state, LevelVoxelGrid grid)
{
    private const int DungeonFloorPlaneWrapBase = 0x17E0;
    private const int RelocatedFloorPlaneWrapBase = 0x4160;

    /// <summary>Draws a scaled 8-bit billboard sprite with viewport clipping, shading, translucency, and puddle reflection.</summary>
    public void DrawScaledSprite(ClassicFramebuffer fb, ReadOnlySpan<byte> srcPixels, in SpriteBlitParams p)
    {
        if (p.Rect.SrcWidth <= 0 || p.Rect.SrcHeight <= 0 || p.Rect.DstWidth <= 0 || p.Rect.DstHeight <= 0)
            return;

        if (srcPixels.Length < p.Rect.SrcWidth * p.Rect.SrcHeight)
            return;

        if (p.Rect.ScreenX + p.Rect.DstWidth > state.Viewport.ClipLeft
            && p.Rect.ScreenX - p.Rect.DstWidth < state.Viewport.ClipRight + 1
            && p.Rect.ScreenY < state.Viewport.ClipBottom + 1
            && p.Rect.ScreenY + p.Rect.DstHeight > state.Viewport.ClipTop)
        {
            state.Spans.LastSpriteDstHeight = (ushort)p.Rect.DstHeight;
            state.Spans.SpriteDstHeightUpdated = true;
        }

        var stepX88 = (p.Rect.SrcWidth << 8) / p.Rect.DstWidth;
        var stepY88 = (p.Rect.SrcHeight << 8) / p.Rect.DstHeight;

        if (stepX88 <= 4 || stepY88 <= 4 || !TryClipSpriteRect(p.Rect, stepX88, stepY88, out var bounds))
            return;

        var lightTable = p.Shading.LightTable;
        var lut = lightTable != null ? lightTable.Entries : [];
        var lutRows = lightTable != null ? lightTable.RowCount : 0;

        if (p.Flags.Translucent && lutRows > 0)
            DrawTranslucentSprite(fb.Pixels, srcPixels, in p, in bounds, lut, lutRows);
        else DrawOpaqueSprite(fb.Pixels, srcPixels, in p, in bounds, lut, lutRows);

        if (p.Flags.IsReflectPuddle)
        {
            LevelPuddleReflection.Apply(
                fb, in state.Viewport, p.Rect.ScreenX, p.Rect.ScreenY, p.Rect.DstWidth, p.Rect.DstHeight, state.Viewport.HorizonY);
        }
    }

    private bool TryClipSpriteRect(in SpriteBlitRect rect, int stepX88, int stepY88, out SpriteClippedBounds bounds)
    {
        var startX = rect.ScreenX;
        var startY = rect.ScreenY;
        var endX = rect.ScreenX + rect.DstWidth;
        var endY = rect.ScreenY + rect.DstHeight;
        var srcXStart88 = 0;
        var srcYStart88 = 0;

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

        bounds = new(startX, startY, endX, endY, srcXStart88, srcYStart88, stepX88, stepY88);
        return startX < endX && startY < endY;
    }

    private void DrawTranslucentSprite(
        Span<byte> fbPixels,
        ReadOnlySpan<byte> srcPixels,
        in SpriteBlitParams p,
        in SpriteClippedBounds bounds,
        ReadOnlySpan<byte> lut,
        int lutRows)
    {
        var isZoomedIn = (short)(ushort)(bounds.StepX88 & 0xFFFF) < 0x0100;
        var startColOffset = 0;

        if (p.Flags.StackSlot == SpriteScalerStackSlot.FloorPlaneFlat)
            state.Spans.LastScalerStackPackedBpp = p.Flags.Mirror;
        else if (p.Flags.StackSlot == SpriteScalerStackSlot.WallPlaneFlat && isZoomedIn)
            state.Spans.LastScalerStackPackedBpp = true;

        var packedBpp = p.Flags.StackSlot == SpriteScalerStackSlot.WallPlaneFlat
            ? state.Spans.LastMapFlatScalerStackPackedBpp
            : state.Spans.LastScalerStackPackedBpp;

        if (!packedBpp)
        {
            startColOffset = (ushort)(bounds.SrcXStart88 & 0xFFFF) >> 8;

            if (p.Flags.Mirror)
                startColOffset = p.Rect.SrcWidth - 1 - startColOffset;
        }

        var wrapFloorPlane = grid.Meta.AreaKind is ArenaAreaKind.Dungeon or ArenaAreaKind.Interior
            && grid.FloorPlane.Length == LevelSpriteTranslucentBlit.FullFloorPlaneWords
            ? grid.FloorPlane
            : [];
        var wrapBase = state.Spans.SubscreenRelocatedPlanes
            ? RelocatedFloorPlaneWrapBase
            : DungeonFloorPlaneWrapBase;
        LevelSpriteTranslucentBlit.DrawRows(
            fbPixels, srcPixels, in p, in bounds, startColOffset, isZoomedIn,
            wrapFloorPlane, wrapBase, state.Spans.SubscreenRelocatedPlanes, lut, lutRows);
    }

    private void DrawOpaqueSprite(
        Span<byte> fbPixels,
        ReadOnlySpan<byte> srcPixels,
        in SpriteBlitParams p,
        in SpriteClippedBounds bounds,
        ReadOnlySpan<byte> lut,
        int lutRows)
    {
        var flags = p.Flags;
        UpdateOpaqueScalerStack(in flags, bounds.StepX88);
        var shadeRowOff = lutRows > 0 ? Math.Clamp(p.Shading.ShadeRow, 0, lutRows - 1) * LightTable.Columns : 0;
        var fullbright = p.Flags.Fullbright || lutRows == 0;
        var srcY88 = bounds.SrcYStart88;

        for (var dy = bounds.StartY; dy < bounds.EndY; dy++)
        {
            var sy = Math.Clamp(srcY88 >> 8, 0, p.Rect.SrcHeight - 1);
            var srcRowBase = sy * p.Rect.SrcWidth;
            var dstRowBase = dy * LevelRasterConstants.ScreenStride;
            var srcX88 = bounds.SrcXStart88;

            for (var dx = bounds.StartX; dx < bounds.EndX; dx++)
            {
                var sx = Math.Clamp(srcX88 >> 8, 0, p.Rect.SrcWidth - 1);

                if (p.Flags.Mirror)
                    sx = (p.Rect.SrcWidth - 1) - sx;

                var texel = srcPixels[srcRowBase + sx];

                if (texel != 0)
                    fbPixels[dstRowBase + dx] = fullbright ? texel : lut[shadeRowOff + texel];

                srcX88 += bounds.StepX88;
            }

            srcY88 += bounds.StepY88;
        }
    }

    private void UpdateOpaqueScalerStack(in SpriteBlitFlags flags, int stepX88)
    {
        switch (flags.StackSlot)
        {
            case SpriteScalerStackSlot.FloorPlaneFlat:
                state.Spans.LastScalerStackPackedBpp = flags.Mirror;
                break;
            case SpriteScalerStackSlot.WallPlaneFlat:
                state.Spans.LastMapFlatScalerStackPackedBpp = flags.IsPackedDfa;

                if ((short)(ushort)(stepX88 & 0xFFFF) < 0x0100)
                    state.Spans.LastScalerStackPackedBpp = true;

                break;
            default:
                state.Spans.LastScalerStackPackedBpp = flags.IsPackedDfa;
                state.Spans.LastMapFlatScalerStackPackedBpp = true;
                break;
        }
    }
}
