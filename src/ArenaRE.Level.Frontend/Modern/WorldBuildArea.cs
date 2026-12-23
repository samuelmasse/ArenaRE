namespace ArenaRE;

/// <summary>Per-frame area dimensions, ceiling height, and outdoor classification for Modern voxel world builders.</summary>
public readonly record struct WorldBuildArea(
    int CeilH,
    int MapW,
    int MapD,
    int DrawRings,
    bool HasCeiling,
    bool IsOutdoor,
    bool IsWilderness);
