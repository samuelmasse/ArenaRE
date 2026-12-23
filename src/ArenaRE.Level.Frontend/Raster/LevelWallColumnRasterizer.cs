namespace ArenaRE;

/// <summary>Rasterizes clipped solid dark columns, single-story textured wall columns, and multi-story upper wall columns.</summary>
[Level]
public class LevelWallColumnRasterizer(LevelRasterState state)
{
    /// <summary>Fills a single clipped vertical dark or fog column.</summary>
    public void FillDarkColumn(ClassicFramebuffer fb, int screenX, int topY, int bottomY, byte fillColor)
    {
        if (screenX < state.Viewport.ClipLeft || screenX > state.Viewport.ClipRight)
            return;

        var startY = Math.Max(state.Viewport.ClipTop, topY);
        var endY = Math.Min(state.Viewport.ClipBottom, bottomY);

        if (startY > endY)
            return;

        var pixels = fb.Pixels;
        var dst = startY * LevelRasterConstants.ScreenStride + screenX;

        for (var y = startY; y <= endY; y++)
        {
            pixels[dst] = fillColor;
            dst += LevelRasterConstants.ScreenStride;
        }
    }

    /// <summary>Rasterizes one vertical textured wall column with 16.16 V stepping, checkerboard dithering, and dissolve masking.</summary>
    public void DrawWallColumn(ClassicFramebuffer fb, ReadOnlySpan<byte> colMajorTexture, in WallColumnParams p)
    {
        if (p.Texture.TopWallRepeats > 0)
        {
            DrawTopWallColumn(fb, colMajorTexture, in p);
            return;
        }

        if (!TryClipColumnVertical(
                p.ScreenX, p.TopY, p.BottomY, colMajorTexture.Length, out var rawHeight, out var curTop, out var rowCount))
            return;

        var texHeight = p.Texture.TextureHeight > 0 ? p.Texture.TextureHeight : LevelRasterConstants.TextureDim;
        var texStep = (uint)(((ulong)(uint)texHeight << 16) / (uint)rawHeight);
        var colBase = (p.Texture.TextureColumn & (LevelRasterConstants.TextureDim - 1)) * LevelRasterConstants.TextureDim;
        var texPos = (uint)(colBase + p.Texture.TextureStartRow) << 16;

        if (p.TopY < state.Viewport.ClipTop)
            texPos += texStep * (uint)(state.Viewport.ClipTop - p.TopY);

        var dst = curTop * LevelRasterConstants.ScreenStride + p.ScreenX;
        var useDissolve = p.Texture.DissolveFrame >= 0 && p.Texture.DissolveFrame < LevelRasterConstants.DissolveFrameCount;
        ReadOnlySpan<byte> prevTex = state.Spans.PrevWallColMajorTexture;

        if (p.Shading.ShadingMode == PolyShadingMode.Unshaded || p.Shading.LightTable == null)
        {
            DrawUnshadedColumn(fb.Pixels, colMajorTexture, prevTex, dst, curTop, rowCount, texPos, texStep, useDissolve, in p);
            return;
        }

        if (p.Shading.ShadingMode == PolyShadingMode.Translucent)
        {
            DrawTranslucentColumn(fb.Pixels, colMajorTexture, prevTex, dst, curTop, rowCount, texPos, texStep, useDissolve, in p);
            return;
        }

        DrawShadedColumn(fb.Pixels, colMajorTexture, prevTex, dst, curTop, rowCount, texPos, texStep, useDissolve, in p);
    }

    /// <summary>Rasterizes a vertically repeating multi-story upper wall column with checkerboard shading parity.</summary>
    public void DrawTopWallColumn(ClassicFramebuffer fb, ReadOnlySpan<byte> colMajorTexture, in WallColumnParams p)
    {
        if (!TryClipColumnVertical(
                p.ScreenX, p.TopY, p.BottomY, colMajorTexture.Length, out var rawHeight, out var curTop, out var rowCount))
            return;

        var repeats = Math.Max(1, p.Texture.TopWallRepeats);
        var texHeight = p.Texture.TextureHeight > 0 ? p.Texture.TextureHeight : LevelRasterConstants.TextureDim;
        var texStep = (uint)(((ulong)(uint)texHeight * (uint)repeats << 16) / (uint)rawHeight);
        var texMask = texHeight - 1;
        uint texPos = 0;

        if (p.TopY < state.Viewport.ClipTop)
            texPos += texStep * (uint)(state.Viewport.ClipTop - p.TopY);

        var colBase = (p.Texture.TextureColumn & (LevelRasterConstants.TextureDim - 1)) * LevelRasterConstants.TextureDim;
        var dst = curTop * LevelRasterConstants.ScreenStride + p.ScreenX;

        if (p.Shading.ShadingMode == PolyShadingMode.Unshaded || p.Shading.LightTable == null)
        {
            DrawUnshadedTopColumn(fb.Pixels, colMajorTexture, colBase, dst, rowCount, texPos, texStep, texMask, p.Shading.TransparentZero);
            return;
        }

        DrawShadedTopColumn(fb.Pixels, colMajorTexture, colBase, dst, curTop, rowCount, texPos, texStep, texMask, in p);
    }

    private bool TryClipColumnVertical(
        int screenX,
        int topY,
        int bottomY,
        int textureLength,
        out int rawHeight,
        out int curTop,
        out int rowCount)
    {
        rawHeight = bottomY - topY;
        curTop = 0;
        rowCount = 0;

        if (screenX < state.Viewport.ClipLeft || screenX > state.Viewport.ClipRight)
            return false;

        if (rawHeight <= 0 || textureLength < LevelRasterConstants.TexturePixelCount)
            return false;

        curTop = topY < state.Viewport.ClipTop ? state.Viewport.ClipTop : topY;
        var curBot = bottomY > state.Viewport.ClipBottom ? state.Viewport.ClipBottom : bottomY;
        rowCount = curBot - curTop;
        return rowCount > 0;
    }

    private static void DrawUnshadedColumn(
        Span<byte> pixels,
        ReadOnlySpan<byte> colMajorTexture,
        ReadOnlySpan<byte> prevColMajorTexture,
        int dst,
        int curTop,
        int rowCount,
        uint texPos,
        uint texStep,
        bool useDissolve,
        in WallColumnParams p)
    {
        for (var i = 0; i < rowCount; i++)
        {
            if (!useDissolve || LevelDoorTextureBuilder.TestPasswallDissolvePixel(p.ScreenX, curTop + i, p.Texture.DissolveFrame))
            {
                var texel = SampleWallTexel(colMajorTexture, prevColMajorTexture, texPos);

                if (!p.Shading.TransparentZero || texel != 0)
                    pixels[dst] = texel;
            }

            texPos += texStep;
            dst += LevelRasterConstants.ScreenStride;
        }
    }

    private static void DrawTranslucentColumn(
        Span<byte> pixels,
        ReadOnlySpan<byte> colMajorTexture,
        ReadOnlySpan<byte> prevColMajorTexture,
        int dst,
        int curTop,
        int rowCount,
        uint texPos,
        uint texStep,
        bool useDissolve,
        in WallColumnParams p)
    {
        var lut = p.Shading.LightTable!.EmsEntries;
        ComputeShadeRowOffsets(p.Shading, out var rowAOff, out var rowBOff);

        for (var i = 0; i < rowCount; i++)
        {
            var y = curTop + i;

            if (!useDissolve || LevelDoorTextureBuilder.TestPasswallDissolvePixel(p.ScreenX, y, p.Texture.DissolveFrame))
            {
                var texel = SampleWallTexel(colMajorTexture, prevColMajorTexture, texPos);

                if (!p.Shading.TransparentZero || texel != 0)
                {
                    var shadeOff = ((p.ScreenX ^ y) & 1) == 0 ? rowAOff : rowBOff;
                    pixels[dst] = lut[shadeOff + pixels[dst]];
                }
            }

            texPos += texStep;
            dst += LevelRasterConstants.ScreenStride;
        }
    }

    private static void DrawShadedColumn(
        Span<byte> pixels,
        ReadOnlySpan<byte> colMajorTexture,
        ReadOnlySpan<byte> prevColMajorTexture,
        int dst,
        int curTop,
        int rowCount,
        uint texPos,
        uint texStep,
        bool useDissolve,
        in WallColumnParams p)
    {
        var lut = p.Shading.LightTable!.EmsEntries;
        ComputeShadeRowOffsets(p.Shading, out var rowAOff, out var rowBOff);
        var curShadeOff = ((p.ScreenX ^ curTop) & 1) == 0 ? rowAOff : rowBOff;
        var altShadeOff = curShadeOff == rowAOff ? rowBOff : rowAOff;

        for (var i = 0; i < rowCount; i++)
        {
            if (!useDissolve || LevelDoorTextureBuilder.TestPasswallDissolvePixel(p.ScreenX, curTop + i, p.Texture.DissolveFrame))
            {
                var texel = SampleWallTexel(colMajorTexture, prevColMajorTexture, texPos);

                if (!p.Shading.TransparentZero || texel != 0)
                    pixels[dst] = lut[curShadeOff + texel];
            }

            (curShadeOff, altShadeOff) = (altShadeOff, curShadeOff);
            texPos += texStep;
            dst += LevelRasterConstants.ScreenStride;
        }
    }

    private static byte SampleWallTexel(
        ReadOnlySpan<byte> colMajorTexture,
        ReadOnlySpan<byte> prevColMajorTexture,
        uint texPos)
    {
        var rawIdx = (short)(texPos >> 16);

        if (rawIdx < 0)
        {
            return prevColMajorTexture.Length >= LevelRasterConstants.TexturePixelCount
                ? prevColMajorTexture[(LevelRasterConstants.TexturePixelCount + rawIdx) & (LevelRasterConstants.TexturePixelCount - 1)]
                : (byte)0;
        }

        return colMajorTexture[rawIdx & (LevelRasterConstants.TexturePixelCount - 1)];
    }

    private static void DrawUnshadedTopColumn(
        Span<byte> pixels,
        ReadOnlySpan<byte> colMajorTexture,
        int colBase,
        int dst,
        int rowCount,
        uint texPos,
        uint texStep,
        int texMask,
        bool transparentZero)
    {
        for (var i = 0; i < rowCount; i++)
        {
            var rowIdx = (int)(texPos >> 16) & texMask;
            var texel = colMajorTexture[colBase + rowIdx];

            if (!transparentZero || texel != 0)
                pixels[dst] = texel;

            texPos += texStep;
            dst += LevelRasterConstants.ScreenStride;
        }
    }

    private static void DrawShadedTopColumn(
        Span<byte> pixels,
        ReadOnlySpan<byte> colMajorTexture,
        int colBase,
        int dst,
        int curTop,
        int rowCount,
        uint texPos,
        uint texStep,
        int texMask,
        in WallColumnParams p)
    {
        var lut = p.Shading.LightTable!.EmsEntries;
        ComputeShadeRowOffsets(p.Shading, out var rowAOff, out var rowBOff);
        var curShadeOff = ((p.ScreenX ^ curTop) & 1) == 0 ? rowAOff : rowBOff;
        var altShadeOff = curShadeOff == rowAOff ? rowBOff : rowAOff;

        for (var i = 0; i < rowCount; i++)
        {
            var rowIdx = (int)(texPos >> 16) & texMask;
            var texel = colMajorTexture[colBase + rowIdx];

            if (!p.Shading.TransparentZero || texel != 0)
                pixels[dst] = lut[curShadeOff + texel];

            (curShadeOff, altShadeOff) = (altShadeOff, curShadeOff);
            texPos += texStep;
            dst += LevelRasterConstants.ScreenStride;
        }
    }

    private static void ComputeShadeRowOffsets(in WallColumnShading shading, out int rowAOff, out int rowBOff)
    {
        var maxRow = shading.LightTable!.RowCount - 1;
        rowAOff = Math.Clamp(shading.ShadeRowA, 0, maxRow) * LightTable.Columns;
        rowBOff = shading.ShadingMode == PolyShadingMode.Dithered
            ? Math.Clamp(shading.ShadeRowB, 0, maxRow) * LightTable.Columns
            : rowAOff;
    }
}
