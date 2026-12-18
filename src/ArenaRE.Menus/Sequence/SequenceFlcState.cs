namespace ArenaRE;

/// <summary>Per-step FLIC decoder progress and PIT timing state.</summary>
public struct SequenceFlcState
{
    /// <summary>Active FLIC frame decoder, or <see langword="null"/> when playing an image slide.</summary>
    public FlcDecoder? Decoder;

    /// <summary>Number of frames decoded and presented so far.</summary>
    public int FramesDecoded;

    /// <summary>Total playable frame count for the current FLIC movie.</summary>
    public int TotalFrames;

    /// <summary>PIT tick count between consecutive FLIC frames.</summary>
    public int FrameDelayTicks;

    /// <summary>Duration in seconds between consecutive FLIC frames.</summary>
    public double FrameDelay;
}
