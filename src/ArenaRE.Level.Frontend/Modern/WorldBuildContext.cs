namespace ArenaRE;

/// <summary>Shared per-frame geometry emission parameters for Modern voxel world builders.</summary>
public readonly record struct WorldBuildContext(
    WorldBuildCamera Camera,
    WorldBuildArea Area,
    WorldBuildSurface Surface);
