namespace ArenaRE;

/// <summary>Inline Page 1 character name edit buffer and blink timer state.</summary>
public struct CharSheetNameEditState
{
    /// <summary>Whether inline character renaming is active.</summary>
    public bool IsEditing;

    /// <summary>Draft character name text.</summary>
    public string DraftName;

    /// <summary>Caret character index inside <see cref="DraftName"/>.</summary>
    public int CaretPos;

    /// <summary>Elapsed seconds toward the next caret blink toggle.</summary>
    public double BlinkTimer;

    /// <summary>Whether the edit caret is currently visible.</summary>
    public bool CursorBlinkOn;
}
