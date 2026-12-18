namespace ArenaRE;

/// <summary>Single queued FLIC movie and optional subtitle/logbook segment inside <see cref="VisionState"/>.</summary>
public readonly record struct VisionSegment(
    string MovieName,
    int TextId,
    byte TextColorIndex,
    bool LoopMovie,
    bool FadeOutAfter,
    bool RecordLogbookEntry);
