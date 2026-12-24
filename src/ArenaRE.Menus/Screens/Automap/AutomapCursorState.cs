namespace ArenaRE;

/// <summary>Cursor position, fade-out cursor snapshot, caret timer, and max edit length for the Automap.</summary>
public struct AutomapCursorState
{
    /// <summary>Live cursor position in 320x200 classic coordinates.</summary>
    public Vec2i CursorPos;

    /// <summary>Frozen cursor position preserved during exit fade-out.</summary>
    public Vec2i FadeOutCursorPos;

    /// <summary>Accumulated caret blink timer in seconds.</summary>
    public double CaretTimer;

    /// <summary>Classic 8-poll blink counter for inline automap note editing.</summary>
    public int CaretBlinkCounter;

    /// <summary>Whether the classic XOR caret is currently visible during inline note editing.</summary>
    public bool CaretVisible;

    /// <summary>Maximum allowed characters for the active inline note edit.</summary>
    public int EditMaxChars;
}
