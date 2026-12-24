namespace ArenaRE;

/// <summary>Application-scoped classic 9-slice boxes, formatted message boxes, line edits, popup lists, fonts, and cursor.</summary>
[App]
public class AppUiToolkit(AppAssetCache assets)
{
    /// <summary>Gets FONT_A.DAT (11px serif parchment/menu font).</summary>
    public ArenaFont? FontA => assets.TryGetFont("FONT_A.DAT") ?? assets.DefaultFont;

    /// <summary>Gets FONT_B.DAT (6px compact HUD/label font).</summary>
    public ArenaFont? FontB => assets.TryGetFont("FONT_B.DAT") ?? assets.DefaultFont;

    /// <summary>Gets FONT_C.DAT (14px Gothic header/banner font).</summary>
    public ArenaFont? FontC => assets.TryGetFont("FONT_C.DAT") ?? FontA;

    /// <summary>Gets FONT_S.DAT (5px automap notes font).</summary>
    public ArenaFont? FontS => assets.TryGetFont("FONT_S.DAT") ?? FontB;

    /// <summary>Gets ARENAFNT.DAT (9px standard character sheet / status font).</summary>
    public ArenaFont? ArenaFont => assets.TryGetFont("ARENAFNT.DAT") ?? assets.DefaultFont;

    /// <summary>Gets TEENYFNT.DAT (8px inventory / list / dialogue font).</summary>
    public ArenaFont? TeenyFont => assets.TryGetFont("TEENYFNT.DAT") ?? ArenaFont;

    /// <summary>Gets PARCH.CIF (20x20 torn-edge parchment 9-slice tiles).</summary>
    public CifGraphic? ParchTiles => assets.TryGetCif("PARCH.CIF");

    /// <summary>Gets MARBLE.CIF (3x3 beveled dark-slate 9-slice tiles).</summary>
    public CifGraphic? MarbleTiles => assets.TryGetCif("MARBLE.CIF");

    /// <summary>Gets MARBLE2.CIF (3x3 9-slice tiles for character sheet and level-up popups).</summary>
    public CifGraphic? Marble2Tiles => assets.TryGetCif("MARBLE2.CIF");

    /// <summary>Gets SPPARTS.RCI (3x3 9-slice tiles for Spellmaker popups).</summary>
    public CifGraphic? SpellPartsTiles => assets.TryGetCif("SPPARTS.RCI") ?? MarbleTiles;

    /// <summary>Gets BRASS.CIF (8x8 ornate brass 9-slice tiles).</summary>
    public CifGraphic? BrassTiles => assets.TryGetCif("BRASS.CIF");

    /// <summary>Returns the hover highlight color for <paramref name="baseColor"/>.</summary>
    public static byte GetHoverColor(byte baseColor) => ClassicUiListRenderer.GetHoverColor(baseColor);

    /// <summary>Splits <paramref name="text"/> into pages delimited by form-feed page break <c>0x0C</c>.</summary>
    public static List<string> SplitFormattedPages(string text) => ClassicUiTextFormatter.SplitFormattedPages(text);

    /// <summary>Measures pixel size of formatted message page 0 with default 1px line spacing.</summary>
    public static Vec2i MeasureFormattedMessageSize(ArenaFont font, string text) =>
        ClassicUiTextFormatter.MeasureFormattedMessageSize(font, text, 0, 1);

    /// <summary>Measures pixel size of formatted message page <paramref name="pageIndex"/>.</summary>
    public static Vec2i MeasureFormattedMessageSize(ArenaFont font, string text, int pageIndex, int lineSpacing) =>
        ClassicUiTextFormatter.MeasureFormattedMessageSize(font, text, pageIndex, lineSpacing);

    /// <summary>Computes the proportional scrollbar thumb rectangle inside <paramref name="track"/>.</summary>
    public static Box2i ComputeScrollbarKnobRect(Box2i track, int totalItems, int visibleRows, int scroll) =>
        ClassicUiListRenderer.ComputeScrollbarKnobRect(track, totalItems, visibleRows, scroll);

    /// <summary>Handles a mouse click on the scrollbar arrows or track of <paramref name="layout"/>.</summary>
    public static bool TryHandleScrollbarClick(ArenaListWindowLayout layout, Vec2i cursor, int totalItems, ref int scroll) =>
        ClassicUiListRenderer.TryHandleScrollbarClick(layout, cursor, totalItems, ref scroll);

    /// <summary>Draws Arena's 3D-beveled scrollbar knob inside <paramref name="track"/>.</summary>
    public static void DrawScrollbarKnob(ClassicFramebuffer fb, Box2i track, int totalItems, int visibleRows, int scroll) =>
        ClassicUiListRenderer.DrawScrollbarKnob(fb, track, totalItems, visibleRows, scroll);

    /// <summary>Draws the 16x16 Arena sword cursor (ARENARW.IMG) at <paramref name="pos"/>.</summary>
    public void DrawCursor(ClassicFramebuffer fb, Vec2i pos)
    {
        if (assets.CursorSprite != null)
            fb.DrawImageAt(assets.CursorSprite, pos, true);
    }

    /// <summary>Draws a 9-slice tile box snapped up to integer multiples of the tile size.</summary>
    public Box2i DrawNineSliceBox(ClassicFramebuffer fb, CifGraphic? tiles, int x, int y, int minW, int minH) =>
        ClassicUiBoxHelper.DrawNineSliceBox(fb, tiles, x, y, minW, minH);

    /// <summary>Draws a bordered single-line input field with an XOR blinking block cursor.</summary>
    public Box2i DrawLineEditBox(
        ClassicFramebuffer fb, ClassicLineEdit edit, ArenaFont? font, Box2i boxRect, byte bgColor, byte borderColor, byte textColor) =>
        ClassicUiBoxHelper.DrawLineEditBox(fb, edit, font, boxRect, bgColor, borderColor, textColor, true, null);

    /// <summary>Draws a single-line input field for <paramref name="edit"/> inside <paramref name="boxRect"/>.</summary>
    public Box2i DrawLineEditBox(
        ClassicFramebuffer fb,
        ClassicLineEdit edit,
        ArenaFont? font,
        Box2i boxRect,
        byte bgColor,
        byte borderColor,
        byte textColor,
        bool drawBorder,
        byte? cursorColor) =>
        ClassicUiBoxHelper.DrawLineEditBox(fb, edit, font, boxRect, bgColor, borderColor, textColor, drawBorder, cursorColor);

    /// <summary>Renders formatted message-box text inside <paramref name="textBounds"/>.</summary>
    public int DrawFormattedMessageText(
        ClassicFramebuffer fb,
        ArenaFont font,
        string text,
        Box2i textBounds,
        byte defaultColor,
        int pageIndex,
        bool defaultCenter,
        int lineSpacing) =>
        ClassicUiTextFormatter.DrawFormattedMessageText(
            fb, font, text, textBounds, defaultColor, pageIndex, defaultCenter, lineSpacing);

    /// <summary>Measures and draws a 9-slice message box with centered multi-line layout.</summary>
    public Box2i DrawMessageBox(
        ClassicFramebuffer fb,
        CifGraphic? tiles,
        ArenaFont? font,
        string text,
        byte color,
        int margin,
        bool centerX,
        bool centerY,
        int posX,
        int posY,
        int minWidth,
        int maxClipHeight) =>
        DrawMessageBox(fb, tiles, font, text, color, margin, centerX, centerY, posX, posY, minWidth, maxClipHeight, false);

    /// <summary>Measures and draws a 9-slice message box centered or placed at a screen coordinate.</summary>
    public Box2i DrawMessageBox(
        ClassicFramebuffer fb,
        CifGraphic? tiles,
        ArenaFont? font,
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
        if (font == null)
            return default;

        if (ClassicUiTextFormatter.ContainsFormattingCodes(text))
        {
            return ClassicUiBoxHelper.DrawFormattedMessageBox(
                fb, tiles, font, text, color, margin, centerX, centerY, posX, posY, minWidth, maxClipHeight, leftAlignLines);
        }

        var lines = ClassicUiTextFormatter.SplitLines(text);
        var (plainW, plainH, plainRawW, plainRawH) = ClassicUiTextFormatter.MeasureBox(tiles, font, lines, margin, minWidth);
        var px = centerX ? 159 - (plainW >> 1) : posX;
        var py = centerY ? ((maxClipHeight - 1) >> 1) - (plainH >> 1) : posY;
        var plainRect = ClassicUiBoxHelper.DrawNineSliceBox(fb, tiles, px, py, plainW, plainH);
        var textY = plainRect.Min.Y + margin + ((plainH - plainRawH + 1) >> 1);
        var step = font.Height + 1;
        var textLeft = (centerX ? 159 - (plainRawW >> 1) : posX) + margin + ((plainW - plainRawW) >> 1);

        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];

            if (line.Length == 0)
                continue;

            if (leftAlignLines || lines.Count == 1)
                fb.DrawText(font, line, new(textLeft, textY + i * step), color);
            else fb.DrawTextCentered(font, line, (plainRect.Min.X + plainRect.Max.X) >> 1, textY + i * step, color);
        }

        return plainRect;
    }

    /// <summary>Draws stacked 9-slice menu boxes with centered title text.</summary>
    public Box2i[] DrawStackedMenu(
        ClassicFramebuffer fb,
        CifGraphic? tiles,
        ArenaFont? font,
        string title,
        IReadOnlyList<string> items,
        Vec2i cursorPos,
        byte textColor,
        byte highlightColor,
        int margin,
        int clipHeight) =>
        DrawStackedMenu(fb, tiles, font, title, items, cursorPos, textColor, highlightColor, margin, clipHeight, false);

    /// <summary>Draws stacked 9-slice menu boxes (title box plus vertically stacked option boxes).</summary>
    public Box2i[] DrawStackedMenu(
        ClassicFramebuffer fb,
        CifGraphic? tiles,
        ArenaFont? font,
        string title,
        IReadOnlyList<string> items,
        Vec2i cursorPos,
        byte textColor,
        byte highlightColor,
        int margin,
        int clipHeight,
        bool leftAlignTitle) =>
        ClassicUiBoxHelper.DrawStackedMenu(fb, tiles, font, title, items, textColor, margin, clipHeight, leftAlignTitle);

    /// <summary>Draws a scrollable popup list window using its default panel fonts.</summary>
    public ArenaListWindowLayout DrawListWindow(
        ClassicFramebuffer fb,
        ArenaListKind kind,
        string? title,
        IReadOnlyList<string> items,
        int scroll,
        int selectedIndex,
        Vec2i cursorPos) =>
        DrawListWindow(fb, kind, title, items, scroll, selectedIndex, cursorPos, null, null);

    /// <summary>Draws a scrollable popup list window with optional font overrides and live scrollbar geometry.</summary>
    public ArenaListWindowLayout DrawListWindow(
        ClassicFramebuffer fb,
        ArenaListKind kind,
        string? title,
        IReadOnlyList<string> items,
        int scroll,
        int selectedIndex,
        Vec2i cursorPos,
        ArenaFont? fontOverride,
        ArenaFont? titleFontOverride)
    {
        var spec = ClassicUiListRenderer.PanelSpecs[(int)kind];
        var panel = assets.TryGetImage(spec.ImgName);

        if (panel != null)
            fb.DrawImage(panel);

        var font = fontOverride ?? ResolveFontByKind(spec.FontKind);

        if (spec.Title.HasTitle && !string.IsNullOrEmpty(title))
        {
            var titleFont = titleFontOverride ?? ResolveFontByKind(spec.Title.TitleFontKind);

            if (titleFont != null)
                fb.DrawTextCentered(titleFont, title, 160, spec.Title.TitleY, spec.Title.TitleColor);
        }

        var rowH = font != null ? font.Height : 9;
        var rects = spec.Rects;
        var visRows = Math.Max(1, (rects.LinesRect.Max.Y - rects.LinesRect.Min.Y) / rowH);
        var layout = new ArenaListWindowLayout(rects.UpRect, rects.DownRect, rects.ScrollRect, rects.LinesRect, rowH, visRows);
        ClassicUiListRenderer.DrawScrollbarKnob(fb, rects.ScrollRect, items.Count, visRows, scroll);

        if (font != null)
            DrawListRows(fb, font, spec, items, scroll, selectedIndex, visRows, rowH);

        return layout;
    }

    /// <summary>Draws the HUD corner bar-list inside the bottom-right panel of P1.IMG.</summary>
    public ArenaListWindowLayout DrawHudBarList(
        ClassicFramebuffer fb,
        IReadOnlyList<string> items,
        int scroll,
        int selectedIndex,
        Vec2i cursorPos)
    {
        var upRect = new Box2i(new(207, 151), new(217, 159));
        var dnRect = new Box2i(new(207, 189), new(217, 197));
        var scrollRect = new Box2i(new(209, 161), new(216, 187));
        var linesRect = new Box2i(new(222, 153), new(306, 195));
        var font = TeenyFont;
        var rowH = font != null ? font.Height : 8;
        var visRows = Math.Max(1, (linesRect.Max.Y - linesRect.Min.Y) / rowH);
        var layout = new ArenaListWindowLayout(upRect, dnRect, scrollRect, linesRect, rowH, visRows);
        ClassicUiListRenderer.DrawScrollbarKnob(fb, scrollRect, items.Count, visRows, scroll);

        if (font != null)
        {
            for (var r = 0; r < visRows && scroll + r < items.Count; r++)
            {
                var idx = scroll + r;
                var active = idx == selectedIndex;
                var color = active ? (byte)0xFC : (byte)0xFD;
                fb.DrawText(font, items[idx], new(linesRect.Min.X + 1, linesRect.Min.Y + 1 + r * rowH), color);
            }
        }

        return layout;
    }

    private static void DrawListRows(
        ClassicFramebuffer fb,
        ArenaFont font,
        ArenaUiListPanelSpec spec,
        IReadOnlyList<string> items,
        int scroll,
        int selectedIndex,
        int visRows,
        int rowH)
    {
        var hlColor = ClassicUiListRenderer.GetHoverColor(spec.FgColor);
        var rects = spec.Rects;

        for (var r = 0; r < visRows && scroll + r < items.Count; r++)
        {
            var idx = scroll + r;
            var active = idx == selectedIndex;
            ClassicUiListRenderer.DrawListRowSegments(
                fb,
                font,
                items[idx],
                rects.LinesRect.Min.X + 1,
                rects.LinesRect.Max.X,
                rects.LinesRect.Min.Y + 1 + r * rowH,
                active ? hlColor : spec.FgColor,
                active,
                spec.RightAlignFinal);
        }
    }

    private ArenaFont? ResolveFontByKind(int fontKind) => fontKind switch
    {
        4 => FontC,
        3 => ArenaFont,
        2 => FontA,
        _ => TeenyFont,
    };
}
