namespace ArenaRE;

/// <summary>Classic indexed text, stacked parchment/marble menu, and block-caret drawing helpers for character creation.</summary>
[App]
public class AppCharCreationTextRenderer(AppMenuHost host)
{
    private const byte ColorEscapeCode = 0x09;

    /// <summary>Draws a centered title box and vertically stacked option boxes, supporting inline color escapes.</summary>
    public Box2i[] DrawFormattedStackedMenu(
        CifGraphic? tiles,
        ArenaFont? font,
        string title,
        IReadOnlyList<string> items,
        byte textColor,
        int margin,
        int clipHeight)
    {
        var itemRects = new Box2i[items.Count];

        if (font == null)
            return itemRects;

        var titleLines = SplitLines(title);
        var maxContentW = MeasureMaxWidthIgnoringColorCodes(font, titleLines);
        var itemLines = new List<string>[items.Count];

        for (var i = 0; i < items.Count; i++)
        {
            itemLines[i] = SplitLines(items[i]);
            maxContentW = Math.Max(maxContentW, MeasureMaxWidthIgnoringColorCodes(font, itemLines[i]));
        }

        var rawMinW = maxContentW + margin * 2;
        var (titleW, titleH, titleRawH) = MeasureBox(tiles, font, titleLines, margin, rawMinW);
        var totalUnsnappedH = titleRawH;

        for (var i = 0; i < items.Count; i++)
            totalUnsnappedH += Math.Max(1, itemLines[i].Count) * (font.Height + 1) + margin * 2;

        var startX = 159 - (titleW >> 1);
        var y = (clipHeight >> 1) - (totalUnsnappedH >> 1);
        var tRect = host.Ui.DrawNineSliceBox(host.Screen, tiles, startX, y, titleW, titleH);
        DrawCenteredColoredLines(font, titleLines, tRect, margin, titleH, titleRawH, textColor, null);
        y += titleH;

        for (var i = 0; i < items.Count; i++)
        {
            var (itemW, itemH, itemRawH) = MeasureBox(tiles, font, itemLines[i], margin, rawMinW);
            var iRect = host.Ui.DrawNineSliceBox(host.Screen, tiles, startX, y, itemW, itemH);
            itemRects[i] = iRect;
            DrawCenteredColoredLines(font, itemLines[i], iRect, margin, itemH, itemRawH, textColor, null);
            y += itemH;
        }

        return itemRects;
    }

    /// <summary>Draws text clipped vertically to [<paramref name="clipMinY"/>, <paramref name="clipMaxY"/>).</summary>
    public void DrawTextClippedVertical(
        ArenaFont font,
        string text,
        int x,
        int y,
        byte color,
        int clipMinY,
        int clipMaxY)
    {
        var cursorX = x;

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

            DrawSingleGlyphClipped(font, ch, glyphW, cursorX, y, color, clipMinY, clipMaxY);
            cursorX += glyphW;
        }
    }

    /// <summary>Draws the classic XOR block text caret at <paramref name="caretIndex"/> inside <paramref name="text"/>.</summary>
    public void DrawXorBlockCaret(ArenaFont font, string text, Vec2i inputPos, int caretIndex, byte xorColor)
    {
        var clamped = Math.Clamp(caretIndex, 0, text.Length);
        var caretX = inputPos.X + font.MeasureText(text.AsSpan(0, clamped));
        var chUnder = clamped < text.Length ? text[clamped] : '\0';
        var caretW = chUnder > ' ' ? font.GetGlyphWidth(chUnder) : font.SpaceWidth;
        var caretH = Math.Max(1, font.Height - 1);
        var pixels = host.Screen.Pixels;

        for (var row = 0; row < caretH; row++)
        {
            var py = inputPos.Y + row;

            if ((uint)py >= ClassicFramebuffer.Height)
                continue;

            var rowBase = py * ClassicFramebuffer.Width;

            for (var col = 0; col < caretW; col++)
            {
                var px = caretX + col;

                if ((uint)px < ClassicFramebuffer.Width)
                    pixels[rowBase + px] ^= xorColor;
            }
        }
    }

    private void DrawCenteredColoredLines(
        ArenaFont font,
        List<string> lines,
        Box2i rect,
        int margin,
        int boxH,
        int rawH,
        byte defaultColor,
        byte? overrideColor)
    {
        var textY = rect.Min.Y + margin + ((boxH - rawH + 1) >> 1);
        var step = font.Height + 1;
        var centerX = (rect.Min.X + rect.Max.X) >> 1;

        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];

            if (line.Length == 0)
                continue;

            var lineW = MeasureWidthIgnoringColorCodes(font, line);
            var cursorX = centerX - (lineW >> 1);
            var y = textY + i * step;
            DrawColoredLine(font, line, cursorX, y, defaultColor, overrideColor);
        }
    }

    private void DrawColoredLine(
        ArenaFont font,
        string line,
        int cursorX,
        int y,
        byte defaultColor,
        byte? overrideColor)
    {
        var activeColor = overrideColor ?? defaultColor;

        for (var c = 0; c < line.Length; c++)
        {
            var ch = line[c];

            if (ch == (char)ColorEscapeCode && c + 1 < line.Length)
            {
                var codeColor = (byte)line[++c];

                if (!overrideColor.HasValue)
                    activeColor = codeColor;

                continue;
            }

            if (ch == ' ')
            {
                cursorX += font.SpaceWidth;
                continue;
            }

            var glyphW = font.GetGlyphWidth(ch);

            if (glyphW <= 0)
                continue;

            DrawSingleGlyphClipped(font, ch, glyphW, cursorX, y, activeColor, 0, ClassicFramebuffer.Height);
            cursorX += glyphW;
        }
    }

    private void DrawSingleGlyphClipped(
        ArenaFont font,
        char ch,
        int glyphW,
        int x,
        int y,
        byte color,
        int clipMinY,
        int clipMaxY)
    {
        var pixels = host.Screen.Pixels;

        for (var row = 0; row < font.Height; row++)
        {
            var py = y + row;

            if (py < clipMinY || py >= clipMaxY || (uint)py >= ClassicFramebuffer.Height)
                continue;

            var mask = font.GetGlyphRowMask(ch, row);
            var rowBase = py * ClassicFramebuffer.Width;

            for (var col = 0; col < glyphW; col++)
            {
                if ((mask & 0x8000) != 0)
                {
                    var px = x + col;

                    if ((uint)px < ClassicFramebuffer.Width)
                        pixels[rowBase + px] = color;
                }

                mask <<= 1;
            }
        }
    }

    private static (int BoxW, int BoxH, int RawH) MeasureBox(
        CifGraphic? tiles,
        ArenaFont font,
        List<string> lines,
        int margin,
        int minWidth)
    {
        var tw = tiles != null && tiles.Frames.Count >= 9 ? tiles.Frames[0].Size.X : 8;
        var th = tiles != null && tiles.Frames.Count >= 9 ? tiles.Frames[0].Size.Y : 8;
        var rawW = Math.Max(minWidth, MeasureMaxWidthIgnoringColorCodes(font, lines) + margin * 2);
        var rawH = Math.Max(1, lines.Count) * (font.Height + 1) + margin * 2;
        var boxW = Math.Max(tw * 2, ((rawW + tw - 1) / tw) * tw);
        var boxH = Math.Max(th * 2, ((rawH + th - 1) / th) * th);
        return (boxW, boxH, rawH);
    }

    private static int MeasureMaxWidthIgnoringColorCodes(ArenaFont font, List<string> lines)
    {
        var maxW = 0;

        for (var i = 0; i < lines.Count; i++)
            maxW = Math.Max(maxW, MeasureWidthIgnoringColorCodes(font, lines[i]));

        return maxW;
    }

    private static int MeasureWidthIgnoringColorCodes(ArenaFont font, string line)
    {
        var width = 0;

        for (var i = 0; i < line.Length; i++)
        {
            var ch = line[i];

            if (ch == (char)ColorEscapeCode && i + 1 < line.Length)
            {
                i++;
                continue;
            }

            width += ch == ' ' ? font.SpaceWidth : font.GetGlyphWidth(ch);
        }

        return width;
    }

    private static List<string> SplitLines(string text)
    {
        var normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        var raw = normalized.Split('\n');
        var list = new List<string>(raw.Length);

        for (var i = 0; i < raw.Length; i++)
            list.Add(raw[i]);

        while (list.Count > 1 && list[^1].Length == 0)
            list.RemoveAt(list.Count - 1);

        return list;
    }
}
