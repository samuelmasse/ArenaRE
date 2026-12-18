namespace ArenaRE;

/// <summary>Projected 2D textured screen vertex for convex polygon scanline filling.</summary>
/// <param name="ScreenX">Integer screen X coordinate.</param>
/// <param name="ScreenY">Integer screen Y coordinate.</param>
/// <param name="U">Horizontal texel coordinate in 8.8 fixed point.</param>
/// <param name="V">Vertical texel coordinate in 10.6 fixed point.</param>
public readonly record struct ProjectedPolyVertex(short ScreenX, short ScreenY, short U, short V);
