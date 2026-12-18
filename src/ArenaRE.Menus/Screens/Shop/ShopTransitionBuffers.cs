namespace ArenaRE;

/// <summary>Owns pixel snapshot buffers, palette transition buffers, and the classic palette fader for shop transitions.</summary>
public class ShopTransitionBuffers
{
    private readonly ClassicPaletteFade fade = new();
    private readonly byte[] dissolveFromPixels = new byte[ClassicFramebuffer.PixelCount];
    private readonly byte[] dissolveToPixels = new byte[ClassicFramebuffer.PixelCount];
    private readonly byte[] transitionPixels = new byte[ClassicFramebuffer.PixelCount];
    private readonly byte[] transitionPalRgb6 = new byte[ArenaPalette.RawByteCount];
    private readonly byte[] backdropPixels = new byte[ClassicFramebuffer.PixelCount];
    private readonly byte[] entryHoldPixels = new byte[ClassicFramebuffer.PixelCount];
    private Action? pendingDissolveAction;

    /// <summary>Gets the classic palette fade and direct-upload controller.</summary>
    public ClassicPaletteFade Fade => fade;

    /// <summary>Gets the source pixel buffer for 62-retrace dissolves.</summary>
    public byte[] DissolveFromPixels => dissolveFromPixels;

    /// <summary>Gets the target pixel buffer for 62-retrace dissolves.</summary>
    public byte[] DissolveToPixels => dissolveToPixels;

    /// <summary>Gets the frozen screen snapshot held across palette uploads and fades.</summary>
    public byte[] TransitionPixels => transitionPixels;

    /// <summary>Gets the 6-bit VGA palette held across palette uploads and fades.</summary>
    public byte[] TransitionPalRgb6 => transitionPalRgb6;

    /// <summary>Gets the frozen 3D building interior backdrop captured on shop entry.</summary>
    public byte[] BackdropPixels => backdropPixels;

    /// <summary>Gets the optional pre-flip snapshot shown during the initial 3-retrace palette hold.</summary>
    public byte[] EntryHoldPixels => entryHoldPixels;

    /// <summary>Gets or sets the callback invoked when the active pixel dissolve finishes.</summary>
    public Action? PendingDissolveAction
    {
        get => pendingDissolveAction;
        set => pendingDissolveAction = value;
    }
}
