namespace ArenaRE;

/// <summary>Active blocking message-box payload held while <see cref="ActivePlayModal.MessageBox"/> is open.</summary>
/// <param name="Text">Rendered message body text.</param>
/// <param name="TextColor">Palette index used for text glyphs.</param>
/// <param name="ClipBottom">Vertical clipping bottom in classic screen pixels.</param>
/// <param name="Margin">Interior border margin in pixels.</param>
/// <param name="OnDismiss">Optional callback invoked after dismissal completes.</param>
/// <param name="Instant">Whether the box presented instantaneously without pixel dissolve.</param>
public readonly record struct PlayMessageBoxData(
    string Text,
    byte TextColor,
    int ClipBottom,
    int Margin,
    Action? OnDismiss,
    bool Instant);
