namespace ArenaRE;

/// <summary>Interactive cursor, warning, and frame-delay state for <see cref="TitleMenuState"/>.</summary>
public struct TitleMenuUiState
{
    /// <summary>Loaded title menu background graphic.</summary>
    public ImgGraphic? MenuImage;

    /// <summary>Cursor position in 320x200 classic coordinates.</summary>
    public Vec2i CursorPosition;

    /// <summary>Currently highlighted keyboard menu item index, or -1.</summary>
    public int KeyboardIndex;

    /// <summary>Whether the classic low-disk-space warning dialog is currently visible.</summary>
    public bool ShowLowDiskWarning;

    /// <summary>Resolved localized low-disk-space warning text.</summary>
    public string LowDiskMessage;

    /// <summary>Whether held mouse buttons must be released before accepting clicks.</summary>
    public bool AwaitingMouseRelease;

    /// <summary>Optional PIT-tick frame delay interval in seconds.</summary>
    public double FrameDelayInterval;

    /// <summary>Accumulated elapsed seconds for frame-delay throttling.</summary>
    public double DelayAccumulator;
}
