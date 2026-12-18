namespace ArenaRE;

/// <summary>Result of scanning the 64x64 wilderness grid for the nearest matching block ID.</summary>
public readonly record struct WildernessNearestBlockResult(
    bool Found,
    Vec2i BlockCoord,
    int Distance,
    byte BlockId);
