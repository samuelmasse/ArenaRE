namespace ArenaRE;

/// <summary>World-space 4-corner quad submitted to horizontal cap and polygon rendering.</summary>
/// <param name="V0">First quad corner.</param>
/// <param name="V1">Second quad corner.</param>
/// <param name="V2">Third quad corner.</param>
/// <param name="V3">Fourth quad corner.</param>
public readonly record struct WorldQuad3D(WorldCorner3D V0, WorldCorner3D V1, WorldCorner3D V2, WorldCorner3D V3);
