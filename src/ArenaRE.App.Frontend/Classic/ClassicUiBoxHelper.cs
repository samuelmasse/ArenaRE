namespace ArenaRE;

/// <summary>Pure classic 9-slice panel, formatted message box, and single-line caret drawing helpers.</summary>
public static class ClassicUiBoxHelper
{
    /// <summary>Draws a 9-slice tile box snapped up to integer multiples of the tile size.</summary>
    public static Box2i DrawNineSliceBox(ClassicFramebuffer fb, CifGraphic? tiles, int x, int y, int minW, int minH)
    {
        if (tiles == null || tiles.Frames.Count < 9)
        {
            var box = new Box2i(new(x, y), new(x + minW, y + minH));
            fb.DrawBox(box, fb.FindNearestColor(28, 22, 20), fb.FindNearestColor(172, 138, 72));
            return box;
        }

        var tw = tiles.Frames[0].Size.X;
        var th = tiles.Frames[0].Size.Y;
        var cols = Math.Max(2, (minW + tw - 1) / tw);
        var rows = Math.Max(2, (minH + th - 1) / th);

        for (var r = 0; r < rows; r++)
        {
            var rowKind = r == 0 ? 0 : r == rows - 1 ? 6 : 3;

            for (var c = 0; c < cols; c++)
            {
                var colKind = c == 0 ? 0 : c == cols - 1 ? 2 : 1;
                fb.DrawCifFrame(tiles, rowKind + colKind, new(x + c * tw, y + r * th), true);
            }
        }

        return new(new(x, y), new(x + cols * tw, y + rows * th));
    }

    /// <summary>Draws a single-line input field for <paramref name="edit"/> inside <paramref name="boxRect"/>.</summary>
    public static Box2i DrawLineEditBox(
        ClassicFramebuffer fb,
        ClassicLineEdit edit,
        ArenaFont? font,
        Box2i boxRect,
        byte bgColor,
        byte borderColor,
        byte textColor,
        bool drawBorder,
        byte? cursorColor)
    {
        if (drawBorder)
            fb.DrawBox(boxRect, bgColor, borderColor);
        else fb.FillRect(boxRect, bgColor);

        if (font == null)
            return boxRect;

        var boxH = Math.Max(1, boxRect.Max.Y - boxRect.Min.Y);
        var textX = boxRect.Min.X + 4;
        var textY = boxRect.Min.Y + Math.Max(1, (boxH - font.Height) >> 1);
        var innerRect = new Box2i(
            new(textX, textY),
            new(Math.Max(textX, boxRect.Max.X - 3), Math.Min(boxRect.Max.Y - 1, textY + font.Height)));
        var text = edit.Text;

        if (text.Length > 0)
            fb.DrawText(font, text, new(textX, textY), textColor);

        if (edit.IsCursorVisible)
            DrawLineEditCaret(fb, edit, font, boxRect, text, textX, textY, bgColor, textColor, cursorColor);

        return innerRect;
    }

    /// <summary>Measures and draws a formatted 9-slice message box honoring inline color and alignment codes.</summary>
    public static Box2i DrawFormattedMessageBox(
        ClassicFramebuffer fb,
        CifGraphic? tiles,
        ArenaFont font,
        string text,
        byte color,
        int margin,
        bool centerX,
        bool centerY,
        int posX,
        int posY,
        int minWidth,
        int maxClipHeight) =>
        DrawFormattedMessageBox(fb, tiles, font, text, color, margin, centerX, centerY, posX, posY, minWidth, maxClipHeight, false);

    /// <summary>Measures and draws a formatted 9-slice message box with configurable default line alignment.</summary>
    public static Box2i DrawFormattedMessageBox(
        ClassicFramebuffer fb,
        CifGraphic? tiles,
        ArenaFont font,
        string text,
        byte color,
        int margin,
        bool centerX,
        bool centerY,
        int posX,
        int posY,
        int minWidth,
        int maxClipHeight,
        bool leftAlignLines)
    {
        var measured = ClassicUiTextFormatter.MeasureFormattedMessageSize(font, text, 0, 1);
        var tw = tiles != null && tiles.Frames.Count >= 9 ? tiles.Frames[0].Size.X : 8;
        var th = tiles != null && tiles.Frames.Count >= 9 ? tiles.Frames[0].Size.Y : 8;
        var rawW = Math.Max(minWidth, measured.X + margin * 2);
        var rawH = Math.Max(font.Height + 1, measured.Y) + margin * 2;
        var boxW = Math.Min(ClassicFramebuffer.Width, Math.Max(tw * 2, ((rawW + tw - 1) / tw) * tw));
        var snappedH = Math.Min(maxClipHeight, ((rawH + th - 1) / th) * th);
        var boxH = Math.Min(maxClipHeight, Math.Max(th * 2, snappedH));
        var x = centerX ? Math.Max(0, 159 - (boxW >> 1)) : posX;
        var y = centerY ? Math.Max(0, ((maxClipHeight - 1) >> 1) - (snappedH >> 1)) : posY;
        var rect = DrawNineSliceBox(fb, tiles, x, y, boxW, boxH);
        var textTop = rect.Min.Y + margin + Math.Max(0, (snappedH - rawH + 1) >> 1);
        var bounds = new Box2i(new(rect.Min.X + margin, textTop), new(rect.Max.X - margin, rect.Max.Y - margin + 1));
        ClassicUiTextFormatter.DrawFormattedMessageText(fb, font, text, bounds, color, 0, !leftAlignLines, 1);
        return rect;
    }

    /// <summary>Draws stacked 9-slice menu boxes (title box plus vertically stacked option boxes).</summary>
    public static Box2i[] DrawStackedMenu(
        ClassicFramebuffer fb,
        CifGraphic? tiles,
        ArenaFont? font,
        string title,
        IReadOnlyList<string> items,
        byte textColor,
        int margin,
        int clipHeight,
        bool leftAlignTitle)
    {
        var itemRects = new Box2i[items.Count];

        if (font == null)
            return itemRects;

        var titleLines = ClassicUiTextFormatter.SplitLines(title);
        var (itemLines, maxContentW, itemsUnsnappedH) = MeasureStackedItems(font, titleLines, items, margin);
        var (titleW, titleH, titleRawW, titleRawH) =
            ClassicUiTextFormatter.MeasureBoxIgnoringColorCodes(tiles, font, titleLines, margin, maxContentW + margin * 2);
        var startX = 159 - (titleW >> 1);
        var y = (clipHeight >> 1) - ((titleRawH + itemsUnsnappedH) >> 1);
        var tRect = DrawNineSliceBox(fb, tiles, startX, y, titleW, titleH);

        if (leftAlignTitle)
        {
            ClassicUiTextFormatter.DrawLeftAlignedLines(
                fb, font, title, titleLines, tRect, margin, titleW, titleRawW, titleH, titleRawH, textColor);
        }
        else ClassicUiTextFormatter.DrawCenteredLines(fb, font, titleLines, tRect, margin, titleH, titleRawH, textColor);

        y += titleH;
        DrawStackedItemBoxes(fb, tiles, font, itemLines, itemRects, startX, y, maxContentW, margin, textColor);
        return itemRects;
    }

    private static (List<string>[] ItemLines, int MaxContentW, int ItemsUnsnappedH) MeasureStackedItems(
        ArenaFont font, List<string> titleLines, IReadOnlyList<string> items, int margin)
    {
        var maxContentW = ClassicUiTextFormatter.MeasureMaxWidthIgnoringColorCodes(font, titleLines);
        var itemLines = new List<string>[items.Count];
        var itemsUnsnappedH = 0;

        for (var i = 0; i < items.Count; i++)
        {
            itemLines[i] = ClassicUiTextFormatter.SplitLines(items[i]);
            maxContentW = Math.Max(maxContentW, ClassicUiTextFormatter.MeasureMaxWidthIgnoringColorCodes(font, itemLines[i]));
            itemsUnsnappedH += Math.Max(1, itemLines[i].Count) * (font.Height + 1) + margin * 2;
        }

        return (itemLines, maxContentW, itemsUnsnappedH);
    }

    private static void DrawStackedItemBoxes(
        ClassicFramebuffer fb,
        CifGraphic? tiles,
        ArenaFont font,
        List<string>[] itemLines,
        Box2i[] itemRects,
        int startX,
        int y,
        int maxContentW,
        int margin,
        byte textColor)
    {
        for (var i = 0; i < itemLines.Length; i++)
        {
            var (itemW, itemH, _, itemRawH) =
                ClassicUiTextFormatter.MeasureBoxIgnoringColorCodes(tiles, font, itemLines[i], margin, maxContentW + margin * 2);
            var iRect = DrawNineSliceBox(fb, tiles, startX, y, itemW, itemH);
            itemRects[i] = iRect;
            ClassicUiTextFormatter.DrawCenteredLines(fb, font, itemLines[i], iRect, margin, itemH, itemRawH, textColor);
            y += itemH;
        }
    }

    /// <summary>
    /// Computes the classic menu-bounded cursor position for a stacked menu, warping an initially out-of-bounds
    /// cursor to the classic horizontal quarter-center and vertical midpoint, or clamping once moved.
    /// </summary>
    public static Vec2i ClampOrWarpMenuCursor(Vec2i rawPos, Vec2i openedRawPos, Box2i firstRect, Box2i lastRect)
    {
        var minX = firstRect.Min.X;
        var maxX = firstRect.Max.X - 1;
        var minY = firstRect.Min.Y;
        var maxY = lastRect.Max.Y - 1;
        var inside = rawPos.X >= minX && rawPos.X <= maxX && rawPos.Y >= minY && rawPos.Y <= maxY;

        if (!inside && rawPos == openedRawPos)
            return new(Math.Clamp((minX + maxX) >> 2, minX, maxX), Math.Clamp((minY + maxY) >> 1, minY, Math.Max(minY, maxY - 1)));

        return new(Math.Clamp(rawPos.X, minX, maxX), Math.Clamp(rawPos.Y, minY, Math.Max(minY, maxY - 1)));
    }

    private static void DrawLineEditCaret(
        ClassicFramebuffer fb,
        ClassicLineEdit edit,
        ArenaFont font,
        Box2i boxRect,
        string text,
        int textX,
        int textY,
        byte bgColor,
        byte textColor,
        byte? cursorColor)
    {
        var caretX = textX + edit.MeasurePrefixWidth(font, edit.CursorIndex);
        var chUnder = edit.CursorIndex < text.Length ? text[edit.CursorIndex] : ' ';
        var caretW = chUnder > ' ' ? Math.Max(2, font.GetGlyphWidth(chUnder)) : Math.Max(3, font.SpaceWidth);
        var caretH = Math.Max(1, font.Height - 1);
        var clipLeft = Math.Max(0, boxRect.Min.X + 1);
        var clipRight = Math.Min(ClassicFramebuffer.Width, boxRect.Max.X - 1);
        var x0 = Math.Clamp(caretX, clipLeft, clipRight);
        var x1 = Math.Clamp(caretX + caretW, clipLeft, clipRight);
        var y0 = Math.Clamp(textY, 0, ClassicFramebuffer.Height);
        var y1 = Math.Clamp(textY + caretH, 0, ClassicFramebuffer.Height);

        if (x1 <= x0 || y1 <= y0)
            return;

        if (cursorColor.HasValue)
        {
            fb.FillRect(new(new(x0, y0), new(x1, y1)), cursorColor.Value);

            if (chUnder > ' ')
                fb.DrawText(font, text.AsSpan(edit.CursorIndex, 1), new(caretX, textY), bgColor);

            return;
        }

        XorCaretRect(fb, new(new(x0, y0), new(x1, y1)), textColor, bgColor);
    }

    private static void XorCaretRect(ClassicFramebuffer fb, Box2i rect, byte textColor, byte bgColor)
    {
        var xorMask = (byte)(textColor ^ bgColor);

        if (xorMask == 0)
            xorMask = textColor != 0 ? textColor : (byte)0xFF;

        var pixels = fb.Pixels;

        for (var py = rect.Min.Y; py < rect.Max.Y; py++)
        {
            var rowOff = py * ClassicFramebuffer.Width;

            for (var px = rect.Min.X; px < rect.Max.X; px++)
                pixels[rowOff + px] ^= xorMask;
        }
    }
}
