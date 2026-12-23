namespace ArenaRE;

/// <summary>Per-frame camera pose, grid tile, and culling flags for Modern voxel world builders.</summary>
public readonly record struct WorldBuildCamera(
    float CamX,
    float CamZ,
    int PlayerCol,
    int PlayerRow,
    float EyeUp,
    float InterpAlpha,
    bool UseClassicFaceCull);
