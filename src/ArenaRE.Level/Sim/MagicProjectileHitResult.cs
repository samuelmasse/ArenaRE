namespace ArenaRE;

/// <summary>Result of testing a projectile against actors, walls, and the player.</summary>
/// <param name="Hit">Whether the projectile impacted something.</param>
/// <param name="HitKind">0 for wall, 1 for creature hit by player projectile, 2 for player hit.</param>
public readonly record struct MagicProjectileHitResult(bool Hit, ushort HitKind);
