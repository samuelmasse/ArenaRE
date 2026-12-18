namespace ArenaRE;

/// <summary>Active playback phase within a single <see cref="SequenceStep"/>.</summary>
public enum SequenceStepPhase
{
    /// <summary>Waiting one VGA retrace before presenting frame 0 of an FLIC movie.</summary>
    FlcFirstPresentWait,

    /// <summary>Stepping PIT-paced FLIC animation frames.</summary>
    FlcPlaying,

    /// <summary>Running a hardware-style pixel dissolve into the image slide.</summary>
    DissolveIn,

    /// <summary>Running a quantized palette fade-in from black.</summary>
    FadeIn,

    /// <summary>Holding the image slide visible on screen.</summary>
    Hold,

    /// <summary>Running a quantized palette fade-out to black.</summary>
    FadeOut,
}
