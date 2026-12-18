namespace ArenaRE;

/// <summary>Descriptor passed into <see cref="LevelScope"/> specifying which Arena level or procedural area to load.</summary>
public readonly record struct LevelDescriptor(
    string MifName,
    int FloorIndex,
    ArenaAreaKind AreaKind,
    int ProvinceIndex,
    int LocationId,
    uint Seed);
