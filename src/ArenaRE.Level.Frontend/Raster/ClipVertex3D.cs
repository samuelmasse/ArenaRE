namespace ArenaRE;

/// <summary>Clipped homogeneous 3D frustum vertex with outcode and fixed-point UVs.</summary>
/// <param name="X">Frustum-scaled X coordinate.</param>
/// <param name="Y">Frustum-scaled Y coordinate.</param>
/// <param name="Z">Biased eye-space Z depth.</param>
/// <param name="Outcode">5-bit view-frustum outcode.</param>
/// <param name="U">Horizontal texel coordinate in 8.8 fixed point.</param>
/// <param name="V">Vertical texel coordinate in 10.6 fixed point.</param>
public readonly record struct ClipVertex3D(short X, short Y, short Z, byte Outcode, short U, short V);
