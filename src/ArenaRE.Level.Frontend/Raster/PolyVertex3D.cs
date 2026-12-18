namespace ArenaRE;

/// <summary>Eye-space 3D textured polygon vertex with 8.8 U and 10.6 V texture coordinates.</summary>
/// <param name="X">Eye-space X coordinate.</param>
/// <param name="Y">Eye-space Y coordinate.</param>
/// <param name="Z">Eye-space Z depth before adding <see cref="LevelRasterConstants.EyeSpaceZBias"/>.</param>
/// <param name="U">Horizontal texel coordinate in 8.8 fixed point.</param>
/// <param name="V">Vertical texel coordinate in 10.6 fixed point.</param>
public readonly record struct PolyVertex3D(short X, short Y, short Z, short U, short V);
