namespace ArenaRE;

/// <summary>Behavioral flags governing return destination, looping, music override, and logbook persistence for a vision.</summary>
public readonly record struct VisionFlags(
    bool ReturnToActiveLevel,
    bool LoopMovie,
    bool KeepCurrentSong,
    bool RecordLogbookEntry);
