namespace ArenaRE;

/// <summary>Pure list panel specifications, scrollbar knob math, scrollbar click hit-testing, and row segment rendering.</summary>
public static class ClassicUiListRenderer
{
    private static readonly ArenaUiListRects StandardPopupRects = new(
        new(new(66, 19), new(75, 28)),
        new(new(66, 92), new(75, 101)),
        new(new(68, 30), new(74, 90)),
        new(new(84, 33), new(234, 93)));

    private static readonly ArenaUiListRects WideStoreRects = new(
        new(new(10, 8), new(22, 20)),
        new(new(10, 99), new(22, 111)),
        new(new(13, 20), new(19, 102)),
        new(new(28, 27), new(293, 103)));

    private static readonly ArenaUiListTitleSpec NoTitle = new(false, 0, 0, 2);

    /// <summary>Classic popup list panel specifications indexed by <see cref="ArenaListKind"/>.</summary>
    public static readonly ArenaUiListPanelSpec[] PanelSpecs =
    [
        new("POPUP.IMG", 0, 0xFD, NoTitle, StandardPopupRects, false),
        new("POPUP3.IMG", 1, 0xFD, NoTitle, WideStoreRects, true),
        new("POPUP4.IMG", 1, 0xFD, NoTitle, WideStoreRects, true),
        new("POPUP.IMG", 3, 0xD5, NoTitle, StandardPopupRects, false),
        new("POPUP5.IMG", 0, 0xFD, NoTitle, StandardPopupRects, false),
        new("LOADSAVE.IMG", 0, 0xFD, NoTitle, StandardPopupRects, false),
        new(
            "POPUP2.IMG",
            2,
            0xFD,
            new(true, 32, 0x01, 4),
            new(
                new(new(64, 19), new(73, 28)),
                new(new(64, 114), new(73, 123)),
                new(new(66, 30), new(72, 110)),
                new(new(84, 45), new(234, 111))),
            false),
        new("POPUP7.IMG", 3, 0xFD, NoTitle, WideStoreRects, true),
        new("POPUP8.IMG", 3, 0xEE, NoTitle, StandardPopupRects, false),
        new(
            "POPUP11.IMG",
            3,
            0x65,
            NoTitle,
            new(
                new(new(53, 6), new(65, 17)),
                new(new(53, 101), new(65, 112)),
                new(new(55, 17), new(64, 101)),
                new(new(72, 19), new(258, 101))),
            false),
        new(
            "NEWPOP.IMG",
            2,
            0xFD,
            new(true, 31, 0x60, 2),
            new(
                new(new(66, 19), new(75, 28)),
                new(new(66, 92), new(75, 101)),
                new(new(68, 30), new(74, 90)),
                new(new(84, 45), new(234, 97))),
            false),
        new("NEWPOP.IMG", 3, 0xFD, NoTitle, StandardPopupRects, false),
    ];

    /// <summary>Returns the classic hover/highlight palette index for <paramref name="baseColor"/>.</summary>
    public static byte GetHoverColor(byte baseColor) => baseColor switch
    {
        0xFD => 0xFC,
        0xFE => 0xFF,
        0xEE => 0x01,
        0x65 => 0xFD,
        0xD5 => 0xD5,
        _ => 0xFE,
    };

    /// <summary>Computes the proportional scrollbar thumb rectangle inside <paramref name="track"/>.</summary>
    public static Box2i ComputeScrollbarKnobRect(Box2i track, int totalItems, int visibleRows, int scroll)
    {
        var barH = track.Max.Y - track.Min.Y;

        if (barH <= 0)
            return track;

        var vis = Math.Max(1, visibleRows);

        if (totalItems <= vis)
            return new(new(track.Min.X, track.Min.Y), new(track.Max.X, track.Min.Y + barH));

        var q = barH / totalItems;
        var r = barH % totalItems;
        var knobH = Math.Clamp(q * vis + (r * vis) / totalItems, 3, barH);
        var maxTop = totalItems - vis;
        var clampedScroll = Math.Clamp(scroll, 0, maxTop);
        int knobY;

        if (clampedScroll >= maxTop)
            knobY = track.Min.Y + barH - knobH;
        else
        {
            var offsetY = (int)((((long)clampedScroll << 10) * barH) / totalItems) >> 10;
            knobY = Math.Clamp(track.Min.Y + offsetY, track.Min.Y, track.Min.Y + barH - knobH);
        }

        return new(new(track.Min.X, knobY), new(track.Max.X, knobY + knobH));
    }

    /// <summary>Handles a mouse click on the up arrow, down arrow, or scrollbar track of <paramref name="layout"/>.</summary>
    public static bool TryHandleScrollbarClick(ArenaListWindowLayout layout, Vec2i cursor, int totalItems, ref int scroll)
    {
        var vis = Math.Max(1, layout.VisibleRows);
        var maxScroll = Math.Max(0, totalItems - vis);

        if (Contains(layout.UpRect, cursor))
        {
            scroll = Math.Clamp(scroll - 1, 0, maxScroll);
            return true;
        }

        if (Contains(layout.DownRect, cursor))
        {
            scroll = Math.Clamp(scroll + 1, 0, maxScroll);
            return true;
        }

        if (!Contains(layout.ScrollbarRect, cursor))
            return false;

        if (maxScroll == 0 || totalItems <= vis)
        {
            scroll = 0;
            return true;
        }

        var track = layout.ScrollbarRect;
        var barY = track.Min.Y;
        var barH = Math.Max(1, track.Max.Y - barY);
        var knob = ComputeScrollbarKnobRect(track, totalItems, vis, scroll);
        var knobH = knob.Max.Y - knob.Min.Y;
        var targetKnobY = Math.Clamp(cursor.Y - (knobH >> 1), barY, track.Max.Y - knobH);
        var quotient = ((targetKnobY - barY) << 10) / barH;
        var newTop = (int)(((long)quotient * (totalItems + 1)) >> 10);
        scroll = Math.Clamp(newTop, 0, maxScroll);
        return true;
    }

    /// <summary>Draws Arena's 3D-beveled scrollbar knob inside <paramref name="track"/>.</summary>
    public static void DrawScrollbarKnob(ClassicFramebuffer fb, Box2i track, int totalItems, int visibleRows, int scroll)
    {
        var trackH = track.Max.Y - track.Min.Y;

        if (trackH < 4 || totalItems <= 0)
            return;

        var knob = ComputeScrollbarKnobRect(track, totalItems, visibleRows, scroll);
        fb.FillRect(knob, 0xF5);
        fb.FillRect(new(knob.Min, new(knob.Min.X + 1, knob.Max.Y)), 0xF9);
        fb.FillRect(new(new(knob.Min.X, knob.Max.Y - 1), knob.Max), 0xF9);

        if (knob.Max.Y - knob.Min.Y > 1)
            fb.FillRect(new(new(knob.Max.X - 1, knob.Min.Y), new(knob.Max.X, knob.Max.Y - 1)), 0xF2);

        fb.FillRect(new(knob.Min, new(knob.Max.X, knob.Min.Y + 1)), 0xF2);
    }

    /// <summary>Draws a single list row honoring inline tab positions, color switches, centering, and right alignment.</summary>
    public static void DrawListRowSegments(
        ClassicFramebuffer fb,
        ArenaFont font,
        string rowText,
        int leftX,
        int rightX,
        int y,
        byte baseColor,
        bool isHighlighted,
        bool rightAlignFinal)
    {
        if (rowText.Length == 0)
            return;

        if (!HasControlChars(rowText))
        {
            var drawX = rightAlignFinal ? rightX - font.MeasureText(rowText) : leftX;
            fb.DrawText(font, rowText, new(drawX, y), baseColor);
            return;
        }

        var curColor = baseColor;
        var pos = 0;

        while (pos < rowText.Length)
        {
            var (segX, hasExplicitTab) = ParseTabPrefix(rowText, leftX - 1, ref pos);
            var scan = ScanPrintableEnd(rowText, pos);
            var piece = rowText.AsSpan(pos, scan - pos);

            if (scan >= rowText.Length)
            {
                DrawFinalSegment(fb, font, piece, leftX, rightX, y, segX, hasExplicitTab, rightAlignFinal, curColor);
                break;
            }

            pos = DrawDelimitedPiece(
                fb, font, rowText, piece, scan, leftX, rightX, y, segX, hasExplicitTab, isHighlighted, ref curColor);
        }
    }

    private static int ScanPrintableEnd(string rowText, int pos)
    {
        var scan = pos;

        while (scan < rowText.Length && rowText[scan] >= 0x20)
            scan++;

        return scan;
    }

    private static void DrawFinalSegment(
        ClassicFramebuffer fb,
        ArenaFont font,
        ReadOnlySpan<char> piece,
        int leftX,
        int rightX,
        int y,
        int segX,
        bool hasExplicitTab,
        bool rightAlignFinal,
        byte curColor)
    {
        if (piece.Length == 0)
            return;

        var drawX = rightAlignFinal
            ? rightX - font.MeasureText(piece)
            : (hasExplicitTab ? segX + 1 : leftX);
        fb.DrawText(font, piece, new(drawX, y), curColor);
    }

    private static int DrawDelimitedPiece(
        ClassicFramebuffer fb,
        ArenaFont font,
        string rowText,
        ReadOnlySpan<char> piece,
        int scan,
        int leftX,
        int rightX,
        int y,
        int segX,
        bool hasExplicitTab,
        bool isHighlighted,
        ref byte curColor)
    {
        var delim = rowText[scan];

        if (delim == '\x01' && scan + 1 < rowText.Length)
        {
            DrawPieceIfNonEmpty(fb, font, piece, hasExplicitTab ? segX + 1 : leftX, y, curColor);
            var nextColor = (byte)rowText[scan + 1];
            curColor = isHighlighted ? GetHoverColor(nextColor) : nextColor;
            return scan + 2;
        }

        if (delim == '\n')
        {
            DrawPieceIfNonEmpty(fb, font, piece, segX + 1, y, curColor);
            return scan + 1;
        }

        if (delim == '\r')
            return DrawCarriageReturnPiece(fb, font, rowText, piece, scan, leftX, rightX, y, segX, curColor);

        if (delim == '\x08')
        {
            if (piece.Length > 0)
                fb.DrawText(font, piece, new(Math.Max(leftX, rightX - font.MeasureText(piece)), y), curColor);

            return scan + 1;
        }

        DrawPieceIfNonEmpty(fb, font, piece, hasExplicitTab ? segX + 1 : leftX, y, curColor);
        return scan + 1;
    }

    private static int DrawCarriageReturnPiece(
        ClassicFramebuffer fb,
        ArenaFont font,
        string rowText,
        ReadOnlySpan<char> piece,
        int scan,
        int leftX,
        int rightX,
        int y,
        int segX,
        byte curColor)
    {
        var isCrLf = scan + 1 < rowText.Length && rowText[scan + 1] == '\n';

        if (piece.Length > 0)
        {
            if (isCrLf)
                fb.DrawText(font, piece, new(segX + 1, y), curColor);
            else fb.DrawTextCentered(font, piece, (leftX + rightX) >> 1, y, curColor);
        }

        return isCrLf ? scan + 2 : scan + 1;
    }

    private static void DrawPieceIfNonEmpty(
        ClassicFramebuffer fb, ArenaFont font, ReadOnlySpan<char> piece, int x, int y, byte color)
    {
        if (piece.Length > 0)
            fb.DrawText(font, piece, new(x, y), color);
    }

    private static (int SegX, bool HasTab) ParseTabPrefix(string rowText, int defaultX, ref int pos)
    {
        if (rowText[pos] == '\x09'
            && pos + 3 < rowText.Length
            && rowText[pos + 1] is >= '0' and <= '9'
            && rowText[pos + 2] is >= '0' and <= '9'
            && rowText[pos + 3] is >= '0' and <= '9')
        {
            var segX = (rowText[pos + 1] - '0') * 100 + (rowText[pos + 2] - '0') * 10 + (rowText[pos + 3] - '0');
            pos += 4;
            return (segX, true);
        }

        return (defaultX, false);
    }

    private static bool HasControlChars(string text)
    {
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] < 0x20)
                return true;
        }

        return false;
    }

    private static bool Contains(Box2i b, Vec2i p) =>
        p.X >= b.Min.X && p.Y >= b.Min.Y && p.X <= b.Max.X && p.Y <= b.Max.Y;
}
