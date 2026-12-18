namespace ArenaRE;

/// <summary>Result of projecting a point on the celestial sphere into screen offset coordinates.</summary>
/// <param name="PosX">Projected screen X offset when visible, or rotated 3D X when hidden.</param>
/// <param name="PosY">Projected screen Y offset when visible, or rotated 3D Y when hidden.</param>
/// <param name="Visible">Whether rotated depth exceeded <see cref="LevelSkyConstants.CelestialMinDepth"/>.</param>
public readonly record struct SkyPointProjection(ushort PosX, ushort PosY, bool Visible);
