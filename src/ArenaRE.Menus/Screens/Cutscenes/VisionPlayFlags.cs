namespace ArenaRE;

/// <summary>Active segment progression, music, hold stage, and completion flags for <see cref="VisionState"/>.</summary>
public struct VisionPlayFlags
{
    /// <summary>0-based index of the currently playing segment.</summary>
    public int SegmentIndex;

    /// <summary>Whether the active segment loops its FLIC movie until speech or user input ends it.</summary>
    public bool LoopMovie;

    /// <summary>Whether the active segment displays subtitle lines.</summary>
    public bool HasSubtitles;

    /// <summary>Whether this state started its own background music track.</summary>
    public bool StartedOwnMusic;

    /// <summary>Whether finishing resumes the active level instead of mounting a new level.</summary>
    public bool ReturnToActiveLevel;

    /// <summary>Pre-present hold stage (0=live, 1=frame0 on black DAC, 2=blank black VRAM, 3=cancelled backdrop on black DAC).</summary>
    public int PrePresentStage;

    /// <summary>Whether Space/Enter must be released before advancing after a cancel press.</summary>
    public bool WaitingCancelKeyRelease;

    /// <summary>Whether the full vision sequence has completed.</summary>
    public bool IsCompleted;
}
