namespace ArenaRE;

/// <summary>Single cutscene movie, vision, or epilogue image slide inside <see cref="EndingSequenceState"/>.</summary>
public readonly record struct EndingSlide(
    string AssetName,
    int TemplateId,
    bool IsFlc,
    bool IsVision,
    bool LoopMovie,
    byte TextColorIndex,
    bool FadeOutAfter,
    bool IsFullScreenOverlayText);
