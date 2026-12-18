namespace ArenaRE;

/// <summary>Result of testing a projectile position against the voxel wall plane.</summary>
/// <param name="Hit">Whether the projectile struck solid geometry.</param>
/// <param name="SquareOrAux">Packed square offset, open-door column value, or raised-wall top index.</param>
public readonly record struct MagicWallHitResult(bool Hit, ushort SquareOrAux);
