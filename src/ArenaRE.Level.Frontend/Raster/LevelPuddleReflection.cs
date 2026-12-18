namespace ArenaRE;

/// <summary>Applies two-pass horizon reflection over water puddle sentinel pixels in a clipped screen rectangle.</summary>
public static class LevelPuddleReflection
{
    /// <summary>Applies two-pass horizon puddle reflection over the specified viewport-clipped rectangle.</summary>
    public static bool Apply(
        ClassicFramebuffer fb,
        in RasterViewportBounds viewport,
        int rectX,
        int rectY,
        int rectWidth,
        int rectHeight,
        int reflectionHorizonY)
    {
        if (!TryClipPuddleRect(
                in viewport, rectX, rectY, rectWidth, rectHeight, out var leftX, out var topY, out var width, out var height))
            return false;

        var pixels = fb.Pixels;

        for (var row = 0; row < height; row++)
        {
            var y = topY + row;

            if ((uint)y >= ClassicFramebuffer.Height)
                continue;

            var mirrorY = (2 * reflectionHorizonY) - y;
            var upperMirrorY = mirrorY - 1;
            var dstRow = y * LevelRasterConstants.ScreenStride + leftX;
            ApplyPass(pixels, dstRow, mirrorY, leftX, width, LevelRasterConstants.ReflectPrimaryColor);
            ApplyPass(pixels, dstRow, upperMirrorY, leftX, width, LevelRasterConstants.ReflectSecondaryColor);
        }

        return true;
    }

    private static bool TryClipPuddleRect(
        in RasterViewportBounds viewport,
        int rectX,
        int rectY,
        int rectWidth,
        int rectHeight,
        out int leftX,
        out int topY,
        out int width,
        out int height)
    {
        leftX = rectX;
        topY = rectY;
        width = rectWidth;
        height = rectHeight;

        if (leftX < viewport.ClipLeft)
        {
            width += leftX - viewport.ClipLeft;

            if (width <= 0)
                return false;

            leftX = viewport.ClipLeft;
        }

        var rightExcess = leftX + width - viewport.ClipRight;

        if (rightExcess > 0)
        {
            width -= rightExcess;

            if (width <= 0)
                return false;
        }

        var bottomExcess = topY + height - viewport.ClipBottom;

        if (bottomExcess > 0)
        {
            height -= bottomExcess;

            if (height <= 0)
                return false;
        }

        return width > 0 && height > 0 && topY >= 0;
    }

    private static void ApplyPass(
        Span<byte> pixels,
        int dstRow,
        int mirrorY,
        int leftX,
        int width,
        byte sentinelColor)
    {
        if ((uint)mirrorY >= ClassicFramebuffer.Height)
            return;

        var mirrorRow = mirrorY * LevelRasterConstants.ScreenStride + leftX;

        for (var col = 0; col < width; col++)
        {
            if (pixels[dstRow + col] == sentinelColor)
                pixels[dstRow + col] = pixels[mirrorRow + col];
        }
    }
}
