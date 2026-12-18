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

    /// <summary>Maximum allowed characters for the active inline note edit.</summary>
    public int EditMaxChars;
}
