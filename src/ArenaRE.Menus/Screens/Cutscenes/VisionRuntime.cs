namespace ArenaRE;

/// <summary>Mutable runtime container combining vision buffers, segment queue, subtitle lines, and playback state.</summary>
public class VisionRuntime
{
    private readonly CutsceneBuffers buffers = new();
    private readonly List<VisionSegment> segments = [];
    private readonly List<string> lines = [];
    private VisionRequest configuredRequest = VisionRequest.CreateIntroVision();
    private VisionPlayFlags flags;
    private CutsceneFlicState flic;
    private CutsceneSubtitleState subtitles;

    /// <summary>Gets owned fade timer and VRAM scratch buffers.</summary>
    public CutsceneBuffers Buffers => buffers;

    /// <summary>Gets queued vision segments.</summary>
    public List<VisionSegment> Segments => segments;

    /// <summary>Gets word-wrapped subtitle lines for the active segment.</summary>
    public List<string> Lines => lines;

    /// <summary>Gets or sets the configured vision playback request.</summary>
    public VisionRequest ConfiguredRequest
    {
        get => configuredRequest;
        set => configuredRequest = value;
    }

    /// <summary>Gets mutable reference access to playback flags.</summary>
    public ref VisionPlayFlags Flags => ref flags;

    /// <summary>Gets mutable reference access to FLIC movie state.</summary>
    public ref CutsceneFlicState Flic => ref flic;

    /// <summary>Gets mutable reference access to subtitle and speech state.</summary>
    public ref CutsceneSubtitleState Subtitles => ref subtitles;
}
