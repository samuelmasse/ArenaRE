namespace ArenaRE;

/// <summary>Single FLIC movie or timed image slide inside a classic Arena intro or story sequence.</summary>
public readonly record struct SequenceStep(
    SequenceStepKind Kind,
    string AssetName,
    int HoldRetraces,
    bool FadeIn,
    bool FadeOut,
    bool DissolveIn);
