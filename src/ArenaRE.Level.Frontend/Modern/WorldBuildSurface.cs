namespace ArenaRE;

/// <summary>Per-frame ceiling, roof-cap, and animated chasm surface parameters for Modern voxel world builders.</summary>
public readonly record struct WorldBuildSurface(
    uint CeilTexId,
    uint TopTexId,
    int ChasmAnimFrame,
    int WaterShadeRow);
