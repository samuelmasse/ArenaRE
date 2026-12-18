namespace ArenaRE;

/// <summary>Active inline map note editing and hover hit-test state for the Automap.</summary>
public struct AutomapNoteEditState
{
    /// <summary>Whether an inline map note is currently being edited.</summary>
    public bool EditingNote;

    /// <summary>Index of the existing note being edited, or -1 for a new note.</summary>
    public int EditingIndex;

    /// <summary>Index of the note currently under the cursor, or -1.</summary>
    public int HoveredNoteIndex;

    /// <summary>Encoded raw X coordinate of the note being edited.</summary>
    public ushort DraftRawX;

    /// <summary>Y coordinate of the note being edited.</summary>
    public ushort DraftY;

    /// <summary>Screen pixel origin where the edited note text renders.</summary>
    public Vec2i EditScreenPos;

    /// <summary>Draft text for the note being edited.</summary>
    public string DraftNote;

    /// <summary>Caret character offset within <see cref="DraftNote"/>.</summary>
    public int EditCaret;
}
