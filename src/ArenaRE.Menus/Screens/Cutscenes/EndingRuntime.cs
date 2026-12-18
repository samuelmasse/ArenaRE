namespace ArenaRE;

/// <summary>Mutable runtime container combining ending buffers, slide queue, subtitles, and playback state.</summary>
public class EndingRuntime
{
    private readonly CutsceneBuffers buffers = new();
    private readonly List<EndingSlide> slides = [];
    private readonly List<string> lines = [];
    private bool configuredVictory;
    private EndingPlayFlags flags;
    private CutsceneFlicState flic;
    private CutsceneSubtitleState subtitles;
    private ImgGraphic? image;

    /// <summary>Gets owned fade timer and VRAM scratch buffers.</summary>
    public CutsceneBuffers Buffers => buffers;

    /// <summary>Gets ordered ending slides.</summary>
    public List<EndingSlide> Slides => slides;

    /// <summary>Gets word-wrapped subtitle or epilogue lines for the active slide.</summary>
    public List<string> Lines => lines;

    /// <summary>Gets or sets whether the ending is configured for Victory or Defeat.</summary>
    public bool ConfiguredVictory
    {
        get => configuredVictory;
        set => configuredVictory = value;
    }

    /// <summary>Gets or sets the loaded still image for non-FLIC epilogue slides.</summary>
    public ImgGraphic? Image
    {
        get => image;
        set => image = value;
    }

    /// <summary>Gets mutable reference access to ending playback flags.</summary>
    public ref EndingPlayFlags Flags => ref flags;

    /// <summary>Gets mutable reference access to FLIC movie state.</summary>
    public ref CutsceneFlicState Flic => ref flic;

    /// <summary>Gets mutable reference access to subtitle and speech state.</summary>
    public ref CutsceneSubtitleState Subtitles => ref subtitles;
}
