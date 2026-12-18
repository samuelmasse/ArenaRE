namespace ArenaRE;

/// <summary>Active slide flags, pre-present stage, and exit timing state for <see cref="EndingSequenceState"/>.</summary>
public struct EndingPlayFlags
{
    /// <summary>Whether the configured ending is victory (true) or defeat (false).</summary>
    public bool IsVictory;

    /// <summary>Whether background music was started by this state.</summary>
    public bool StartedMusic;

    /// <summary>0-based index of the active slide.</summary>
    public int SlideIndex;

    /// <summary>Whether the active slide uses vision color-key clipping and subtitle overlay.</summary>
    public bool IsVision;

    /// <summary>Whether the active slide loops its FLIC movie until speech or input finishes it.</summary>
    public bool LoopMovie;

    /// <summary>Pre-present hold stage (0=live, 1=frame0 on black DAC, 2=blank black VRAM).</summary>
    public int PrePresentStage;

    /// <summary>Whether Space/Enter must be released before advancing after a cancel press.</summary>
    public bool WaitingCancelKeyRelease;

    /// <summary>Whether post-victory exit is waiting for one game-frame PIT tick before entering the Imperial City.</summary>
    public bool WaitingExitPitTick;
}
