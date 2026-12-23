namespace ArenaRE;

/// <summary>Line-edit caret position, blink timer, and inline character sheet rename state.</summary>
public struct CharCreationEditState
{
    /// <summary>Zero-based caret insertion index inside the character name.</summary>
    public int NameCaret;
    /// <summary>Accumulated blink timer toggling <see cref="CaretVisible"/>.</summary>
    public double CaretBlinkTimer;
    /// <summary>Whether the blinking text caret is currently drawn.</summary>
    public bool CaretVisible;
    /// <summary>Classic 8-poll XOR block caret phase counter.</summary>
    public int CaretBlinkCounter;
    /// <summary>Whether inline name editing is active on <c>CHARSTAT.IMG</c>.</summary>
    public bool EditingSheetName;
    /// <summary>Snapshot of the character name prior to inline sheet editing for Escape cancellation.</summary>
    public string? PreEditSheetName;
}
