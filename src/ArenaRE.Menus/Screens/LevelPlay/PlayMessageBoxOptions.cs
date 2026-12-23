namespace ArenaRE;

/// <summary>Formatting and lifecycle options for opening a gameplay marble message box.</summary>
/// <param name="TextColor">Palette index for body text.</param>
/// <param name="ClipBottom">Vertical clipping bottom in classic screen pixels.</param>
/// <param name="Margin">Interior border margin in pixels.</param>
/// <param name="OnDismiss">Optional callback invoked once the box finishes dismissing.</param>
/// <param name="LeftAlignLines">Whether body lines are left-aligned instead of centered.</param>
/// <param name="Font">Classic bitmap font used to render the message body.</param>
/// <param name="TopBannerText">Optional centered top banner drawn above the box before capture.</param>
/// <param name="Instant">Whether to present immediately without a pixel dissolve animation.</param>
public readonly record struct PlayMessageBoxOptions(
    byte TextColor,
    int ClipBottom,
    int Margin,
    Action? OnDismiss,
    bool LeftAlignLines,
    PlayMessageFont Font,
    string? TopBannerText,
    bool Instant)
{
    /// <summary>Creates standard centered <c>ARENA.FNT</c> message-box options at <paramref name="clipBottom"/>.</summary>
    public static PlayMessageBoxOptions Standard(int clipBottom, Action? onDismiss) =>
        new(0x60, clipBottom, 5, onDismiss, false, PlayMessageFont.Arena, null, false);

    /// <summary>Creates <c>FONT_A.DAT</c> message-box options at <paramref name="clipBottom"/>.</summary>
    public static PlayMessageBoxOptions FontA(int clipBottom, Action? onDismiss) =>
        new(0x60, clipBottom, 5, onDismiss, false, PlayMessageFont.FontA, null, false);

    /// <summary>Creates centered red-text <c>ARENA.FNT</c> spell-cast error box options.</summary>
    public static PlayMessageBoxOptions CastError(Action? onDismiss) =>
        new(0xD4, ClassicFramebuffer.Height, 5, onDismiss, false, PlayMessageFont.Arena, null, false);
}
