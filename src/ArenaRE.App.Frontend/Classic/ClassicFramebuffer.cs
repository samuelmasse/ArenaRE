namespace ArenaRE;

/// <summary>Software 320x200 8-bit palette-indexed framebuffer and live 6-bit VGA DAC palette.</summary>
public class ClassicFramebuffer
{
    /// <summary>Classic framebuffer width in pixels.</summary>
    public const int Width = 320;
    /// <summary>Classic framebuffer height in pixels.</summary>
    public const int Height = 200;
    /// <summary>Total pixel count (320 * 200 = 64,000).</summary>
    public const int PixelCount = Width * Height;

    private readonly byte[] pixels = new byte[PixelCount];
    private readonly byte[] paletteRgb6 = new byte[ArenaPalette.RawByteCount];
    private readonly byte[] paletteRgba8 = new byte[ArenaPalette.ColorCount * 4];

    /// <summary>Gets the writable 320x200 indexed pixel span.</summary>
    public Span<byte> Pixels => pixels;
    /// <summary>Gets the current 768-byte 6-bit VGA DAC palette (values 0..63).</summary>
    public ReadOnlySpan<byte> PaletteRgb6 => paletteRgb6;
    /// <summary>Gets the expanded 1024-byte RGBA8 palette ready for GPU upload.</summary>
    public ReadOnlySpan<byte> PaletteRgba8 => paletteRgba8;

    /// <summary>Creates a black-cleared 320x200 framebuffer with an opaque black palette.</summary>
    public ClassicFramebuffer() => SetPaletteBlack();

    /// <summary>Fills the entire 320x200 screen with palette index <paramref name="color"/>.</summary>
    public void Clear(byte color) => pixels.AsSpan().Fill(color);

    /// <summary>Sets the active VGA DAC palette to all black.</summary>
    public void SetPaletteBlack()
    {
        paletteRgb6.AsSpan().Clear();
        RebuildRgba8();
    }

    /// <summary>Copies <paramref name="palette"/> into the active VGA DAC palette.</summary>
    public void SetPalette(ArenaPalette palette) => SetPaletteRgb6(palette.Rgb6);

    /// <summary>Copies 768 bytes of 6-bit VGA RGB triplets into the active DAC palette.</summary>
    public void SetPaletteRgb6(ReadOnlySpan<byte> rgb6)
    {
        rgb6[..ArenaPalette.RawByteCount].CopyTo(paletteRgb6);
        RebuildRgba8();
    }

    /// <summary>Updates a single 6-bit VGA DAC palette entry and syncs its RGBA8 value.</summary>
    public void SetPaletteEntryRgb6(int index, byte r6, byte g6, byte b6)
    {
        if ((uint)index >= ArenaPalette.ColorCount)
            return;

        var r = (byte)Math.Clamp(r6, (byte)0, (byte)63);
        var g = (byte)Math.Clamp(g6, (byte)0, (byte)63);
        var b = (byte)Math.Clamp(b6, (byte)0, (byte)63);
        var src = index * 3;
        paletteRgb6[src] = r;
        paletteRgb6[src + 1] = g;
        paletteRgb6[src + 2] = b;
        var dst = index * 4;
        paletteRgba8[dst] = ArenaPalette.Expand6To8(r);
        paletteRgba8[dst + 1] = ArenaPalette.Expand6To8(g);
        paletteRgba8[dst + 2] = ArenaPalette.Expand6To8(b);
        paletteRgba8[dst + 3] = 255;
    }

    /// <summary>Copies the current 6-bit VGA DAC palette into <paramref name="destination"/>.</summary>
    public void CopyCurrentPaletteRgb6(Span<byte> destination) => paletteRgb6.AsSpan().CopyTo(destination);

    /// <summary>Linearly interpolates the active 6-bit VGA palette between two source tables.</summary>
    public void SetPaletteInterpolated(ReadOnlySpan<byte> fromRgb6, ReadOnlySpan<byte> toRgb6, float factor)
    {
        var t = Math.Clamp(factor, 0f, 1f);

        for (var i = 0; i < ArenaPalette.RawByteCount; i++)
        {
            var value = fromRgb6[i] + (toRgb6[i] - fromRgb6[i]) * t;
            paletteRgb6[i] = (byte)Math.Clamp((int)MathF.Round(value), 0, 63);
        }

        RebuildRgba8();
    }

    /// <summary>Blits <paramref name="image"/> at its header offset respecting its transparency flag.</summary>
    public void DrawImage(ImgGraphic image) => DrawBufferAt(image.Pixels, image.Size, image.Offset, image.IsTransparent);

    /// <summary>Blits <paramref name="image"/> at an explicit screen-space <paramref name="position"/>.</summary>
    public void DrawImageAt(ImgGraphic image, Vec2i position, bool transparent) =>
        DrawBufferAt(image.Pixels, image.Size, position, transparent);

    /// <summary>Blits one frame of a <see cref="CifGraphic"/> at <paramref name="position"/>.</summary>
    public void DrawCifFrame(CifGraphic cif, int frameIndex, Vec2i position, bool transparent)
    {
        if ((uint)frameIndex >= (uint)cif.Frames.Count)
            return;

        var frame = cif.Frames[frameIndex];
        DrawBufferAt(frame.Pixels, frame.Size, position, transparent);
    }

    /// <summary>Nearest-neighbor blits <paramref name="src"/> of size <paramref name="srcSize"/> into <paramref name="dstRect"/>.</summary>
    public void DrawScaledBuffer(ReadOnlySpan<byte> src, Vec2i srcSize, Box2i dstRect)
    {
        var dstW = dstRect.Max.X - dstRect.Min.X;
        var dstH = dstRect.Max.Y - dstRect.Min.Y;

        if (srcSize.X <= 0 || srcSize.Y <= 0 || dstW <= 0 || dstH <= 0)
            return;

        for (var dy = 0; dy < dstH; dy++)
        {
            var py = dstRect.Min.Y + dy;

            if ((uint)py >= Height)
                continue;

            var sy = (dy * srcSize.Y) / dstH;
            var srcRow = sy * srcSize.X;
            var dstRow = py * Width;

            for (var dx = 0; dx < dstW; dx++)
            {
                var px = dstRect.Min.X + dx;

                if ((uint)px >= Width)
                    continue;

                var sx = (dx * srcSize.X) / dstW;
                pixels[dstRow + px] = src[srcRow + sx];
            }
        }
    }

    /// <summary>Blits a raw indexed pixel buffer onto the framebuffer with screen-edge clipping.</summary>
    public void DrawBufferAt(ReadOnlySpan<byte> src, Vec2i size, Vec2i position, bool transparent)
    {
        if (size.X <= 0 || size.Y <= 0)
            return;

        var startX = Math.Max(0, position.X);
        var startY = Math.Max(0, position.Y);
        var endX = Math.Min(Width, position.X + size.X);
        var endY = Math.Min(Height, position.Y + size.Y);

        if (startX >= endX || startY >= endY)
            return;

        var copyW = endX - startX;
        var srcOffsetX = startX - position.X;

        for (var y = startY; y < endY; y++)
        {
            var srcRow = (y - position.Y) * size.X + srcOffsetX;
            var dstRow = y * Width + startX;

            if (!transparent)
            {
                src.Slice(srcRow, copyW).CopyTo(pixels.AsSpan(dstRow, copyW));
                continue;
            }

            for (var col = 0; col < copyW; col++)
            {
                var px = src[srcRow + col];

                if (px != 0)
                    pixels[dstRow + col] = px;
            }
        }
    }

    /// <summary>Draws a clipped single-line ASCII string using an Arena bitmap <paramref name="font"/>.</summary>
    public void DrawText(ArenaFont font, ReadOnlySpan<char> text, Vec2i position, byte color) =>
        DrawTextCore(font, text, position, color, wrapLinearVram: false);

    /// <summary>Draws a single-line ASCII string with linear Mode 13h VRAM wrapping past the right edge.</summary>
    public void DrawTextLinearWrap(ArenaFont font, ReadOnlySpan<char> text, Vec2i position, byte color) =>
        DrawTextCore(font, text, position, color, wrapLinearVram: true);

    private void DrawTextCore(ArenaFont font, ReadOnlySpan<char> text, Vec2i position, byte color, bool wrapLinearVram)
    {
        var cursorX = position.X;

        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];

            if (ch == ' ')
            {
                cursorX += font.SpaceWidth;
                continue;
            }

            var glyphW = font.GetGlyphWidth(ch);

            if (glyphW <= 0)
                continue;

            DrawGlyph(font, ch, glyphW, cursorX, position.Y, color, wrapLinearVram);
            cursorX += glyphW;
        }
    }

    /// <summary>Draws a horizontally centered ASCII string using an Arena bitmap <paramref name="font"/>.</summary>
    public void DrawTextCentered(ArenaFont font, ReadOnlySpan<char> text, int centerX, int y, byte color)
    {
        var width = font.MeasureText(text);
        DrawText(font, text, new(centerX - (width >> 1), y), color);
    }

    /// <summary>Draws an ASCII string with a 1-pixel drop shadow.</summary>
    public void DrawTextShadow(ArenaFont font, ReadOnlySpan<char> text, Vec2i position, byte color, byte shadowColor)
    {
        DrawText(font, text, new(position.X + 1, position.Y + 1), shadowColor);
        DrawText(font, text, position, color);
    }

    /// <summary>Draws centered ASCII text with a 1-pixel drop shadow.</summary>
    public void DrawTextCenteredShadow(ArenaFont font, ReadOnlySpan<char> text, int centerX, int y, byte color, byte shadowColor)
    {
        var width = font.MeasureText(text);
        DrawTextShadow(font, text, new(centerX - (width >> 1), y), color, shadowColor);
    }

    /// <summary>Draws word-wrapped ASCII text inside <paramref name="bounds"/> and returns the final Y coordinate.</summary>
    public int DrawWrappedText(ArenaFont font, string text, Box2i bounds, byte color, int lineStep)
    {
        var maxW = Math.Max(8, bounds.Max.X - bounds.Min.X);
        var y = bounds.Min.Y;
        var lines = ClassicTextLayout.WrapText(font, text, maxW);

        for (var i = 0; i < lines.Count; i++)
        {
            if (y + font.Height > bounds.Max.Y)
                break;

            DrawText(font, lines[i], new(bounds.Min.X, y), color);
            y += lineStep;
        }

        return y;
    }

    /// <summary>Splits <paramref name="text"/> into lines fitting within <paramref name="maxWidth"/> pixels.</summary>
    public static List<string> WrapText(ArenaFont font, string text, int maxWidth) =>
        ClassicTextLayout.WrapText(font, text, maxWidth);

    /// <summary>Finds the palette index nearest to RGB8 (<paramref name="r"/>, <paramref name="g"/>, <paramref name="b"/>).</summary>
    public byte FindNearestColor(byte r, byte g, byte b)
    {
        var bestIdx = (byte)0;
        var bestDist = int.MaxValue;

        for (var i = 0; i < ArenaPalette.ColorCount; i++)
        {
            var off = i * 4;
            var dr = paletteRgba8[off] - r;
            var dg = paletteRgba8[off + 1] - g;
            var db = paletteRgba8[off + 2] - b;
            var dist = dr * dr + dg * dg + db * db;

            if (dist < bestDist)
            {
                bestDist = dist;
                bestIdx = (byte)i;
            }
        }

        return bestIdx;
    }

    /// <summary>Draws a 1-pixel clipped rectangle outline with palette index <paramref name="color"/>.</summary>
    public void DrawRect(Box2i rect, byte color)
    {
        FillRect(new(rect.Min, new(rect.Max.X, rect.Min.Y + 1)), color);
        FillRect(new(new(rect.Min.X, rect.Max.Y - 1), rect.Max), color);
        FillRect(new(rect.Min, new(rect.Min.X + 1, rect.Max.Y)), color);
        FillRect(new(new(rect.Max.X - 1, rect.Min.Y), rect.Max), color);
    }

    /// <summary>Draws a filled rectangle with a 1-pixel border outline.</summary>
    public void DrawBox(Box2i rect, byte fillColor, byte borderColor)
    {
        FillRect(rect, fillColor);
        DrawRect(rect, borderColor);
    }

    /// <summary>Fills a clipped rectangle with palette index <paramref name="color"/>.</summary>
    public void FillRect(Box2i rect, byte color)
    {
        var minX = Math.Clamp(rect.Min.X, 0, Width);
        var maxX = Math.Clamp(rect.Max.X, 0, Width);
        var minY = Math.Clamp(rect.Min.Y, 0, Height);
        var maxY = Math.Clamp(rect.Max.Y, 0, Height);

        if (minX >= maxX || minY >= maxY)
            return;

        var spanW = maxX - minX;

        for (var y = minY; y < maxY; y++)
            pixels.AsSpan(y * Width + minX, spanW).Fill(color);
    }

    private void DrawGlyph(ArenaFont font, char ch, int glyphW, int x, int y, byte color, bool wrapLinearVram)
    {
        for (var row = 0; row < font.Height; row++)
        {
            var py = y + row;

            if ((uint)py >= Height)
                continue;

            var mask = font.GetGlyphRowMask(ch, row);
            var rowBase = py * Width;

            for (var col = 0; col < glyphW; col++)
            {
                if ((mask & 0x8000) != 0)
                {
                    var px = x + col;
                    if (wrapLinearVram)
                    {
                        var off = rowBase + px;
                        if ((uint)off < PixelCount) pixels[off] = color;
                    }
                    else if ((uint)px < Width) pixels[rowBase + px] = color;
                }
                mask <<= 1;
            }
        }
    }

    private void RebuildRgba8()
    {
        for (var i = 0; i < ArenaPalette.ColorCount; i++)
        {
            var src = i * 3;
            var dst = i * 4;
            paletteRgba8[dst] = ArenaPalette.Expand6To8(paletteRgb6[src]);
            paletteRgba8[dst + 1] = ArenaPalette.Expand6To8(paletteRgb6[src + 1]);
            paletteRgba8[dst + 2] = ArenaPalette.Expand6To8(paletteRgb6[src + 2]);
            paletteRgba8[dst + 3] = 255;
        }
    }
}
