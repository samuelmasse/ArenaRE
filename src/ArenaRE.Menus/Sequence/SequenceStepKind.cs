namespace ArenaRE;

/// <summary>Kind of step executed by <see cref="AppSequencePlayer"/>.</summary>
public enum SequenceStepKind
{
    /// <summary>Animated FLIC movie step.</summary>
    FlcMovie,

    /// <summary>Timed still image slide with optional fade or dissolve.</summary>
    ImageSlide,
}
