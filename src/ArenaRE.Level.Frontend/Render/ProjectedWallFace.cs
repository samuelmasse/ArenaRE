namespace ArenaRE;

/// <summary>Projected screen endpoints, camera endpoints, raw depths, and clipped U span for a vertical wall face.</summary>
/// <param name="Screen">Projected screen-space endpoints.</param>
/// <param name="Camera">Clipped camera-space horizontal endpoints and relative world vertical bounds.</param>
/// <param name="RawZ0">Biased start depth for projection and depth stamping.</param>
/// <param name="RawZ1">Biased end depth for projection and depth stamping.</param>
/// <param name="TexUStart">Clipped starting horizontal texel byte offset.</param>
/// <param name="TexUSpan">Clipped horizontal texel byte span.</param>
public readonly record struct ProjectedWallFace(
    WallSpanScreen Screen,
    WallSpanCamera Camera,
    short RawZ0,
    short RawZ1,
    int TexUStart,
    int TexUSpan);
