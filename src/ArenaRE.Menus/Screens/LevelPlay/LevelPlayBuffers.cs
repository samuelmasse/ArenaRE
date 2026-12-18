namespace ArenaRE;

/// <summary>Owns the classic palette fader, offscreen draw page, and primary 320x200 snapshot buffers for gameplay.</summary>
[Level]
public class LevelPlayBuffers
{
    private readonly ClassicPaletteFade fade = new();
    private readonly ClassicFramebuffer drawPage = new();
    private readonly byte[] worldHudNoCursorPixels = new byte[ClassicFramebuffer.PixelCount];
    private readonly byte[] worldHudShakenCursorPixels = new byte[ClassicFramebuffer.PixelCount];
    private readonly byte[] savedSubscreenRestorePixels = new byte[ClassicFramebuffer.PixelCount];
    private readonly byte[] savedJagarCleanBackdropPixels = new byte[ClassicFramebuffer.PixelCount];
    private readonly byte[] modalDissolveFromPixels = new byte[ClassicFramebuffer.PixelCount];
    private readonly byte[] modalBackdropPixels = new byte[ClassicFramebuffer.PixelCount];

    /// <summary>Gets the classic palette fade and timed hold controller.</summary>
    public ClassicPaletteFade Fade => fade;

    /// <summary>Gets the offscreen 3D rendering page before shaken presentation onto the live framebuffer.</summary>
    public ClassicFramebuffer DrawPage => drawPage;

    /// <summary>Gets the last rendered 3D + HUD pixels without the software mouse cursor.</summary>
    public byte[] WorldHudNoCursorPixels => worldHudNoCursorPixels;

    /// <summary>Gets the cached shaken viewport + cursor pixels for fast static re-presentation.</summary>
    public byte[] WorldHudShakenCursorPixels => worldHudShakenCursorPixels;

    /// <summary>Gets the pre-subscreen framebuffer snapshot restored on Automap, CharSheet, or vision returns.</summary>
    public byte[] SavedSubscreenRestorePixels => savedSubscreenRestorePixels;

    /// <summary>Gets the clean banner-free backdrop captured prior to a Jagar warning vision ambush.</summary>
    public byte[] SavedJagarCleanBackdropPixels => savedJagarCleanBackdropPixels;

    /// <summary>Gets the pre-saved VRAM snapshot used as a modal pixel-dissolve source.</summary>
    public byte[] ModalDissolveFromPixels => modalDissolveFromPixels;

    /// <summary>Gets the clean backdrop behind an active blocking message box.</summary>
    public byte[] ModalBackdropPixels => modalBackdropPixels;
}
