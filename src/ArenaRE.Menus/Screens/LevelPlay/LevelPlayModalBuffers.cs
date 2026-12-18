namespace ArenaRE;

/// <summary>Owns secondary modal pixel buffers, row-146 scratch storage, and inline line editors for gameplay.</summary>
[Level]
public class LevelPlayModalBuffers
{
    /// <summary>Maximum printable answer length for dungeon riddle prompts.</summary>
    public const int MaxRiddleInputLength = 26;

    private readonly byte[] modalBoxPixels = new byte[ClassicFramebuffer.PixelCount];
    private readonly byte[] preTickVramPixels = new byte[ClassicFramebuffer.PixelCount];
    private readonly byte[] drawPageRow146Scratch = new byte[ClassicFramebuffer.Width];
    private readonly ClassicLineEdit riddleEdit = new(MaxRiddleInputLength, digitsOnly: false, escExits: true);
    private readonly ClassicLineEdit campHoursEdit = new(3, digitsOnly: true, escExits: true);

    /// <summary>Gets the rendered blocking message-box pixels.</summary>
    public byte[] ModalBoxPixels => modalBoxPixels;

    /// <summary>Gets the pre-tick live VRAM snapshot captured before HUD bar updates.</summary>
    public byte[] PreTickVramPixels => preTickVramPixels;

    /// <summary>Gets the 320-pixel row-146 scratch buffer preserved for live-3D level-up notices.</summary>
    public byte[] DrawPageRow146Scratch => drawPageRow146Scratch;

    /// <summary>Gets the inline text editor used for dungeon riddle prompts.</summary>
    public ClassicLineEdit RiddleEdit => riddleEdit;

    /// <summary>Gets the inline numeric editor used for camp rest hours prompts.</summary>
    public ClassicLineEdit CampHoursEdit => campHoursEdit;
}
