namespace ArenaRE;

/// <summary>Player identity and key-ring fields stored inside a DOS game-state block.</summary>
public readonly record struct DosSavePlayerIdentity(
    byte RaceIndex,
    byte ClassByte,
    byte Level,
    bool IsFemale,
    byte HomeLocationId,
    string Name,
    byte FaceIndex,
    byte[] HeldKeys);
