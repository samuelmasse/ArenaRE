namespace ArenaRE;

/// <summary>Owned fade timer and dissolve scratch buffers for <see cref="TitleMenuState"/>.</summary>
public class TitleMenuBuffers
{
    private readonly ClassicPaletteFade fade = new();
    private readonly byte[] dissolveFrom = new byte[ClassicFramebuffer.PixelCount];
    private readonly byte[] dissolveTo = new byte[ClassicFramebuffer.PixelCount];

    /// <summary>Gets the palette fade controller.</summary>
    public ClassicPaletteFade Fade => fade;

    /// <summary>Gets the pre-dissolve indexed framebuffer snapshot.</summary>
    public byte[] DissolveFrom => dissolveFrom;

    /// <summary>Gets the post-dissolve indexed framebuffer snapshot.</summary>
    public byte[] DissolveTo => dissolveTo;
}
