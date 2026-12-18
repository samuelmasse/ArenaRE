namespace ArenaRE;

/// <summary>World-space 3D quad corner coordinate.</summary>
/// <param name="X">World X coordinate.</param>
/// <param name="Y">World Y elevation relative to floor plane.</param>
/// <param name="Z">World Z (north-south map Y) coordinate.</param>
public readonly record struct WorldCorner3D(short X, short Y, short Z);
