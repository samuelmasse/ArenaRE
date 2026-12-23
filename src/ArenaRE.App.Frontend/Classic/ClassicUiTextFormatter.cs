namespace ArenaRE;

/// <summary>Pure formatting, measurement, and drawing rules for classic inline-color and paginated message boxes.</summary>
public static class ClassicUiTextFormatter
{
    /// <summary>Splits <paramref name="text"/> into pages delimited by form-feed page break <c>0x0C</c>.</summary>
    public static List<string> SplitFormattedPages(string text)
    {
        var pages = new List<string>();

        if (string.IsNullOrEmpty(text))
        {
            pages.Add(string.Empty);
            return pages;
        }

        var start = 0;

        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '\x09' && i + 1 < text.Length)
            {
                i++;
                continue;
            }

            if (text[i] == '\x0C')
            {
                pages.Add(text[start..i]);
                start = i + 1;
            }
        }

        pages.Add(text[start..]);
        return pages;
    }

    /// <summary>Measures pixel width and height of formatted message page <paramref name="pageIndex"/>.</summary>
    public static Vec2i MeasureFormattedMessageSize(ArenaFont font, string text, int pageIndex, int lineSpacing)
    {
        var parsed = ParseFormattedPage(text, pageIndex, 0xFC, false);
        var maxW = 0;

        for (var i = 0; i < parsed.Count; i++)
            maxW = Math.Max(maxW, MeasureFormattedLineWidth(font, parsed[i].Segments));

        var step = font.Height + Math.Max(0, lineSpacing);
        return new(maxW, Math.Max(1, parsed.Count) * step);
    }

    /// <summary>Renders formatted message-box text inside <paramref name="textBounds"/> and returns the bottom Y.</summary>
    public static int DrawFormattedMessageText(
        ClassicFramebuffer fb,
        ArenaFont font,
        string text,
        Box2i textBounds,
        byte defaultColor,
        int pageIndex,
        bool defaultCenter,
        int lineSpacing)
    {
        var lines = ParseFormattedPage(text, pageIndex, defaultColor, defaultCenter);
        var step = font.Height + Math.Max(0, lineSpacing);
        var centerX = (textBounds.Min.X + textBounds.Max.X) >> 1;
        var y = textBounds.Min.Y;

        for (var i = 0; i < lines.Count; i++)
        {
            if (textBounds.Max.Y > textBounds.Min.Y && y + font.Height > textBounds.Max.Y)
                break;

            var line = lines[i];

            if (line.Segments.Count > 0)
            {
                var lineW = MeasureFormattedLineWidth(font, line.Segments);
                var drawX = line.Centered ? centerX - (lineW >> 1) : textBounds.Min.X;

                for (var s = 0; s < line.Segments.Count; s++)
                {
                    var seg = line.Segments[s];

                    if (seg.Text.Length == 0)
                        continue;

                    fb.DrawText(font, seg.Text, new(drawX, y), seg.Color);
                    drawX += font.MeasureText(seg.Text);
                }
            }

            y += step;
        }

        return y;
    }

    /// <summary>Returns whether <paramref name="text"/> contains carriage-return centering, color escapes, or page breaks.</summary>
    public static bool ContainsFormattingCodes(string text)
    {
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] is '\r' or '\x09' or '\x0C')
                return true;
        }

        return false;
    }

    /// <summary>Computes tile-snapped and raw pixel box dimensions for plain text <paramref name="lines"/>.</summary>
    public static (int BoxW, int BoxH, int RawW, int RawH) MeasureBox(
        CifGraphic? tiles, ArenaFont font, List<string> lines, int margin, int minWidth) =>
        MeasureSnappedBox(tiles, font, lines.Count, MeasureMaxWidth(font, lines), margin, minWidth);

    /// <summary>Computes tile-snapped and raw pixel box dimensions ignoring inline color escape bytes.</summary>
    public static (int BoxW, int BoxH, int RawW, int RawH) MeasureBoxIgnoringColorCodes(
        CifGraphic? tiles, ArenaFont font, List<string> lines, int margin, int minWidth) =>
        MeasureSnappedBox(tiles, font, lines.Count, MeasureMaxWidthIgnoringColorCodes(font, lines), margin, minWidth);

    private static (int BoxW, int BoxH, int RawW, int RawH) MeasureSnappedBox(
        CifGraphic? tiles, ArenaFont font, int lineCount, int maxLineW, int margin, int minWidth)
    {
        var tw = tiles != null && tiles.Frames.Count >= 9 ? tiles.Frames[0].Size.X : 8;
        var th = tiles != null && tiles.Frames.Count >= 9 ? tiles.Frames[0].Size.Y : 8;
        var rawW = Math.Max(minWidth, maxLineW + margin * 2);
        var rawH = Math.Max(1, lineCount) * (font.Height + 1) + margin * 2;
        var boxW = Math.Max(tw * 2, ((rawW + tw - 1) / tw) * tw);
        var boxH = Math.Max(th * 2, ((rawH + th - 1) / th) * th);
        return (boxW, boxH, rawW, rawH);
    }

    /// <summary>Draws horizontally centered lines inside <paramref name="rect"/> honoring inline color escapes.</summary>
    public static void DrawCenteredLines(
        ClassicFramebuffer fb, ArenaFont font, List<string> lines, Box2i rect, int margin, int boxH, int rawH, byte color)
    {
        var textY = rect.Min.Y + margin + ((boxH - rawH + 1) >> 1);
        var step = font.Height + 1;
        var centerX = (rect.Min.X + rect.Max.X) >> 1;

        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];

            if (line.Length == 0)
                continue;

            if (!line.Contains('\x09'))
            {
                fb.DrawTextCentered(font, line, centerX, textY + i * step, color);
                continue;
            }

            var drawX = centerX - (MeasureWidthIgnoringColorCodes(font, line) >> 1);
            DrawColorCodedLine(fb, font, line, drawX, textY + i * step, color);
        }
    }

    /// <summary>Draws lines inside <paramref name="rect"/> left-aligned by default, centering standalone CR-terminated lines.</summary>
    public static void DrawLeftAlignedLines(ClassicFramebuffer fb, ArenaFont font, string rawText, List<string> lines, Box2i rect,
        int margin, int boxW, int rawW, int boxH, int rawH, byte color)
    {
        var textY = rect.Min.Y + margin + ((boxH - rawH + 1) >> 1);
        var step = font.Height + 1;
        var textLeft = (159 - (rawW >> 1)) + margin + ((boxW - rawW) >> 1);
        var centerX = (rect.Min.X + rect.Max.X) >> 1;
        var scanPos = 0;

        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            var endPos = scanPos + line.Length;
            var centered = endPos < rawText.Length && rawText[endPos] == '\r'
                && (endPos + 1 >= rawText.Length || rawText[endPos + 1] != '\n');
            scanPos = endPos + (endPos + 1 < rawText.Length && rawText[endPos] == '\r' && rawText[endPos + 1] == '\n' ? 2 : 1);

            if (line.Length == 0)
                continue;

            var drawX = centered ? centerX - (MeasureWidthIgnoringColorCodes(font, line) >> 1) : textLeft;

            if (!line.Contains('\x09'))
                fb.DrawText(font, line, new(drawX, textY + i * step), color);
            else DrawColorCodedLine(fb, font, line, drawX, textY + i * step, color);
        }
    }

    /// <summary>Measures the widest line in <paramref name="lines"/> honoring classic inline color escape rules.</summary>
    public static int MeasureMaxWidthIgnoringColorCodes(ArenaFont font, List<string> lines)
    {
        var maxW = 0;

        for (var i = 0; i < lines.Count; i++)
            maxW = Math.Max(maxW, MeasureWidthIgnoringColorCodes(font, lines[i]));

        return maxW;
    }

    /// <summary>Splits <paramref name="text"/> on line breaks, stripping trailing empty lines.</summary>
    public static List<string> SplitLines(string text)
    {
        var raw = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');
        var list = new List<string>(raw.Length);

        for (var i = 0; i < raw.Length; i++)
            list.Add(raw[i]);

        while (list.Count > 1 && list[^1].Length == 0)
            list.RemoveAt(list.Count - 1);

        return list;
    }

    private static void DrawColorCodedLine(
        ClassicFramebuffer fb, ArenaFont font, string line, int startX, int y, byte baseColor)
    {
        var drawX = startX;
        var curColor = baseColor;
        var segStart = 0;

        for (var c = 0; c <= line.Length; c++)
        {
            if (c < line.Length && line[c] != '\x09')
                continue;

            if (c > segStart)
            {
                var piece = line.AsSpan(segStart, c - segStart);
                fb.DrawText(font, piece, new(drawX, y), curColor);
                drawX += font.MeasureText(piece);
            }

            if (c + 1 < line.Length)
            {
                curColor = (byte)line[++c];
                segStart = c + 1;
            }
            else segStart = line.Length;
        }
    }

    private static List<ArenaUiFormattedLine> ParseFormattedPage(
        string text, int pageIndex, byte defaultColor, bool defaultCenter)
    {
        var pages = SplitFormattedPages(text);
        var page = (uint)pageIndex < (uint)pages.Count ? pages[pageIndex] : string.Empty;
        var lines = new List<ArenaUiFormattedLine>();
        var segments = new List<ArenaUiFormattedSegment>();
        var sb = new StringBuilder();
        var activeColor = defaultColor;

        for (var i = 0; i < page.Length; i++)
        {
            var ch = page[i];

            if (ch == '\x09' && i + 1 < page.Length)
            {
                FlushSegment(sb, segments, activeColor);
                activeColor = (byte)page[++i];
                continue;
            }

            if (ch == '\r')
            {
                FlushSegment(sb, segments, activeColor);
                lines.Add(new(segments, true));
                segments = [];

                if (i + 1 < page.Length && page[i + 1] == '\n')
                    i++;

                continue;
            }

            if (ch == '\n')
            {
                FlushSegment(sb, segments, activeColor);
                lines.Add(new(segments, false));
                segments = [];
                continue;
            }

            if (ch == '\0')
                break;

            sb.Append(ch);
        }

        FlushSegment(sb, segments, activeColor);

        if (segments.Count > 0 || lines.Count == 0)
            lines.Add(new(segments, defaultCenter));

        return lines;
    }

    private static void FlushSegment(StringBuilder sb, List<ArenaUiFormattedSegment> segments, byte color)
    {
        if (sb.Length > 0)
        {
            segments.Add(new(sb.ToString(), color));
            sb.Clear();
        }
    }

    private static int MeasureFormattedLineWidth(ArenaFont font, List<ArenaUiFormattedSegment> segments)
    {
        var total = 0;

        for (var i = 0; i < segments.Count; i++)
            total += font.MeasureText(segments[i].Text);

        return total;
    }

    private static int MeasureWidthIgnoringColorCodes(ArenaFont font, string line)
    {
        if (!line.Contains('\x09'))
            return font.MeasureText(line);

        var width = 0;

        for (var i = 0; i < line.Length; i++)
        {
            var ch = line[i];

            if (ch == '\x09' && i + 1 < line.Length)
            {
                var colorByte = (byte)line[++i];

                if (colorByte >= 0x20 && colorByte < 0x80)
                    width += colorByte == 0x20 ? font.SpaceWidth : font.GetGlyphWidth((char)colorByte);

                continue;
            }

            width += ch == ' ' ? font.SpaceWidth : font.GetGlyphWidth(ch);
        }

        return width;
    }

    private static int MeasureMaxWidth(ArenaFont font, List<string> lines)
    {
        var maxW = 0;

        for (var i = 0; i < lines.Count; i++)
            maxW = Math.Max(maxW, font.MeasureText(lines[i]));

        return maxW;
    }
}
