namespace ArenaRE;

/// <summary>Runtime playback cursor and timing state for <see cref="AppSequencePlayer"/>.</summary>
public struct SequencePlaybackState
{
    /// <summary>Index of the currently active sequence step.</summary>
    public int StepIndex;

    /// <summary>Active playback phase within the current step.</summary>
    public SequenceStepPhase Phase;

    /// <summary>Elapsed seconds in the active phase.</summary>
    public double Timer;

    /// <summary>Configured hold duration in seconds for image slides.</summary>
    public double HoldDuration;

    /// <summary>Whether all steps in the sequence have completed.</summary>
    public bool IsFinished;

    /// <summary>Whether FLIC movie blits preserve the existing framebuffer backdrop via transparent zero pixels.</summary>
    public bool PreserveFlcBackdrop;

    /// <summary>Nested FLIC decoder state when the active step is a movie.</summary>
    public SequenceFlcState Flc;
}
