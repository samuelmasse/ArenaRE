namespace ArenaRE;

/// <summary>Reusable indexed pixel and 6-bit VGA palette scratch buffers owned by <see cref="AppSequencePlayer"/>.</summary>
public class SequenceBuffers
{
    private readonly byte[] dissolveSource = new byte[ClassicFramebuffer.PixelCount];
    private readonly byte[] dissolveTarget = new byte[ClassicFramebuffer.PixelCount];
    private readonly byte[] blackPalette = new byte[ArenaPalette.RawByteCount];
    private readonly byte[] startPalette = new byte[ArenaPalette.RawByteCount];
    private readonly byte[] targetPalette = new byte[ArenaPalette.RawByteCount];
    private readonly byte[] workPalette = new byte[ArenaPalette.RawByteCount];

    /// <summary>Gets the pre-dissolve indexed pixel scratch buffer.</summary>
    public byte[] DissolveSource => dissolveSource;

    /// <summary>Gets the post-dissolve indexed pixel scratch buffer.</summary>
    public byte[] DissolveTarget => dissolveTarget;

    /// <summary>Gets an all-black 6-bit RGB palette buffer.</summary>
    public byte[] BlackPalette => blackPalette;

    /// <summary>Gets the fade-out starting 6-bit RGB palette buffer.</summary>
    public byte[] StartPalette => startPalette;

    /// <summary>Gets the fade-in target 6-bit RGB palette buffer.</summary>
    public byte[] TargetPalette => targetPalette;

    /// <summary>Gets the interpolated working 6-bit RGB palette buffer.</summary>
    public byte[] WorkPalette => workPalette;
}
