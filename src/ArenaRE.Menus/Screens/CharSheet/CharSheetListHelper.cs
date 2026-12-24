namespace ArenaRE;

/// <summary>Pure index, scroll clamping, row hit-testing, and panel-line formatting helpers for Character Sheet Page 2.</summary>
public static class CharSheetListHelper
{
    /// <summary>Clamps scroll and upper selection bound without forcing selection into view.</summary>
    public static void ClampScrollOnly(ref CharSheetPageState page, int count)
    {
        if (count <= 0)
        {
            page.SelectedRow = -1;
            page.Scroll = 0;
            return;
        }

        if (page.SelectedRow >= count)
            page.SelectedRow = count - 1;

        var maxScroll = Math.Max(0, count - CharSheetLayout.VisibleListRows);
        page.Scroll = Math.Clamp(page.Scroll, 0, maxScroll);
    }

    /// <summary>Clamps selected row and adjusts scroll so the selection stays inside the visible list window.</summary>
    public static void ClampSelectionAndScroll(ref CharSheetPageState page, int count)
    {
        if (count <= 0)
        {
            page.SelectedRow = 0;
            page.Scroll = 0;
            return;
        }

        page.SelectedRow = Math.Clamp(page.SelectedRow, 0, count - 1);

        if (page.SelectedRow < page.Scroll)
            page.Scroll = page.SelectedRow;
        else if (page.SelectedRow >= page.Scroll + CharSheetLayout.VisibleListRows)
            page.Scroll = page.SelectedRow - CharSheetLayout.VisibleListRows + 1;

        var maxScroll = Math.Max(0, count - CharSheetLayout.VisibleListRows);
        page.Scroll = Math.Clamp(page.Scroll, 0, maxScroll);
    }

    /// <summary>Applies a vertical navigation step to Page 2 selection and clamps scroll into view.</summary>
    public static void ApplyVerticalNavigation(ref CharSheetPageState page, int stepY, int count, List<string> panelLines)
    {
        if (stepY < 0)
        {
            if (page.SelectedRow < 0 && count > 0)
                page.SelectedRow = 0;
            else if (page.SelectedRow > 0)
                page.SelectedRow--;

            panelLines.Clear();
            ClampSelectionAndScroll(ref page, count);
        }
        else if (stepY > 0)
        {
            if (page.SelectedRow < 0 && count > 0)
                page.SelectedRow = 0;
            else if (page.SelectedRow + 1 < count)
                page.SelectedRow++;

            panelLines.Clear();
            ClampSelectionAndScroll(ref page, count);
        }
    }

    /// <summary>Hit-tests <paramref name="cursorPos"/> against Page 2 list rows, returning the absolute row or -1.</summary>
    public static int HitTestListRow(Vec2i cursorPos, int scroll, int count)
    {
        var shownRows = Math.Min(count, CharSheetLayout.VisibleListRows);
        var thresholdY = 61;

        for (var row = 0; row < shownRows; row++)
        {
            if (cursorPos.Y <= thresholdY)
                return scroll + row < count ? scroll + row : -1;

            thresholdY += 11;
        }

        return -1;
    }

    /// <summary>Splits a feedback string on line endings and appends non-empty lines to <paramref name="panelLines"/>.</summary>
    public static void AppendFeedbackLine(List<string> panelLines, string? line)
    {
        if (string.IsNullOrEmpty(line))
            return;

        var parts = line.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');

        for (var i = 0; i < parts.Length; i++)
        {
            if (parts[i].Length > 0)
                panelLines.Add(parts[i]);
        }
    }
}
