namespace ArenaRE;

/// <summary>FLIC movie decoder, loop pass, and frame-timer state for vision and ending playback.</summary>
public struct CutsceneFlicState
{
    /// <summary>Loaded FLIC movie asset, if active.</summary>
    public FlcMovie? Movie;

    /// <summary>Active FLIC frame decoder.</summary>
    public FlcDecoder? Decoder;

    /// <summary>Accumulated elapsed seconds toward the next FLIC frame step.</summary>
    public double FrameTimer;

    /// <summary>Number of completed animation loop passes.</summary>
    public int LoopPass;

    /// <summary>Whether post-loop frame 1 is holding for one VGA retrace before resuming PIT cadence.</summary>
    public bool PendingPostLoopFrame1ShortHold;

    /// <summary>Whether the active asset supplied its own native palette.</summary>
    public bool HasNativePalette;
}
