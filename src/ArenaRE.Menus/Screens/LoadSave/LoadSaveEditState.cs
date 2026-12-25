namespace ArenaRE;

/// <summary>Active save-slot text edit and caret blink state.</summary>
public struct LoadSaveEditState
{
    /// <summary>Whether the user is currently typing a save slot label.</summary>
    public bool EditingLabel;

    /// <summary>In-progress save slot label text.</summary>
    public string DraftLabel;

    /// <summary>Caret character index within <see cref="DraftLabel"/>.</summary>
    public int CaretPos;

    /// <summary>Elapsed seconds toward the next caret blink toggle.</summary>
    public double BlinkTimer;

    /// <summary>Classic poll counter driving 8-poll XOR caret blinking during inline label edits.</summary>
    public int BlinkCounter;

    /// <summary>Whether the XOR caret rectangle is currently visible.</summary>
    public bool CursorBlinkOn;

    /// <summary>Whether inline editing is waiting for the triggering mouse click to be released before polling.</summary>
    public bool AwaitingMouseRelease;
}
