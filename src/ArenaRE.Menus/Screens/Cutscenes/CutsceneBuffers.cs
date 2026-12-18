namespace ArenaRE;

/// <summary>Owned fade timer and indexed VRAM scratch buffers shared by vision and ending states.</summary>
public class CutsceneBuffers
{
    private readonly ClassicPaletteFade fade = new();
    private readonly byte[] vramPixels = new byte[ClassicFramebuffer.PixelCount];
    private byte[]? cancelledBackdrop;

    /// <summary>Gets the VGA palette fade and hold timer.</summary>
    public ClassicPaletteFade Fade => fade;

    /// <summary>Gets the 320x200 cutscene VRAM compositing buffer.</summary>
    public byte[] VramPixels => vramPixels;

    /// <summary>Gets or sets an optional preserved pre-movie backdrop held on black DAC during exit.</summary>
    public byte[]? CancelledBackdrop
    {
        get => cancelledBackdrop;
        set => cancelledBackdrop = value;
    }
}
