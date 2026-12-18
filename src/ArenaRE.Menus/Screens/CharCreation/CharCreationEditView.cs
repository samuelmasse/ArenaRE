namespace ArenaRE;

/// <summary>Per-frame text-edit caret, cursor, and backdrop-only render flags for character creation.</summary>
public struct CharCreationEditView
{
    /// <summary>Current cursor caret index inside <see cref="CharacterIdentityDraft.Name"/>.</summary>
    public int NameCaretIndex;
    /// <summary>Whether the blinking text caret is currently visible.</summary>
    public bool CaretVisible;
    /// <summary>Whether inline name editing is active on <c>CHARSTAT.IMG</c>.</summary>
    public bool EditingSheetName;
    /// <summary>Classic 320x200 mouse cursor coordinate.</summary>
    public Vec2i CursorPos;
    /// <summary>Whether to draw the Arena sword cursor sprite.</summary>
    public bool DrawCursor;
    /// <summary>When true, renders only the clean underlying stage backdrop with no dialog, menu, or cursor.</summary>
    public bool BackdropOnly;
}
