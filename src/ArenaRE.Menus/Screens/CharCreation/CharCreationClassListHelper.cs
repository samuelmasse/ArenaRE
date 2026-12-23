namespace ArenaRE;

/// <summary>Pure index and scrollbar math helpers for the 18-class character creation list.</summary>
public static class CharCreationClassListHelper
{
    /// <summary>Applies vertical arrow, page, Home, and End navigation steps to <paramref name="selectedRow"/>.</summary>
    public static void ApplyKeyboardStep(
        int navStep,
        int pageStep,
        bool homePressed,
        bool endPressed,
        int count,
        int visibleRows,
        ref int selectedRow)
    {
        if (navStep < 0 && selectedRow > 0)
            selectedRow--;
        else if (navStep > 0 && selectedRow + 1 < count)
            selectedRow++;
        else if (pageStep < 0)
            selectedRow = Math.Max(0, selectedRow - visibleRows);
        else if (pageStep > 0)
            selectedRow = Math.Min(count - 1, selectedRow + visibleRows);
        else if (homePressed)
            selectedRow = 0;
        else if (endPressed)
            selectedRow = Math.Max(0, count - 1);
    }

    /// <summary>Updates list scroll and clamped selection from a pointer position along the scrollbar track.</summary>
    public static void ApplyScrollbarDrag(
        Box2i scrollbarRect,
        Vec2i cursorPos,
        int itemCount,
        int visibleRows,
        int maxScroll,
        ref int scroll,
        ref int selectedRow)
    {
        var trackH = Math.Max(1, scrollbarRect.Max.Y - scrollbarRect.Min.Y);
        var relY = Math.Clamp(cursorPos.Y - scrollbarRect.Min.Y, 0, trackH);
        scroll = Math.Clamp((relY * maxScroll + (trackH >> 1)) / trackH, 0, maxScroll);
        var maxSel = Math.Min(itemCount - 1, scroll + visibleRows - 1);
        selectedRow = Math.Clamp(selectedRow, scroll, maxSel);
    }

    /// <summary>Ensures <paramref name="scroll"/> keeps <paramref name="selectedRow"/> within the visible row window.</summary>
    public static void ClampScrollToSelection(ref int scroll, int selectedRow, int visibleRows)
    {
        if (selectedRow < scroll)
            scroll = selectedRow;
        else if (selectedRow >= scroll + visibleRows)
            scroll = selectedRow - visibleRows + 1;
    }
}
