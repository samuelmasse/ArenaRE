namespace ArenaRE;

/// <summary>Input throttling and completion state for interactive sequence playback.</summary>
public struct SequenceInputState
{
    /// <summary>Whether held mouse buttons must be released before accepting a click skip.</summary>
    public bool AwaitingMouseRelease;

    /// <summary>Optional PIT-tick frame delay interval in seconds.</summary>
    public double FrameDelayInterval;

    /// <summary>Accumulated elapsed seconds for frame-delay throttling.</summary>
    public double DelayAccumulator;

    /// <summary>Whether Escape and sequence completion should stop active music.</summary>
    public bool StopMusicOnExit;

    /// <summary>Whether the active sequence has completed.</summary>
    public bool IsCompleted;
}
