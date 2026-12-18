namespace ArenaRE;

/// <summary>Launch-tick tile and caster actor slot for pre-step creature projectile bucketing.</summary>
/// <param name="Tile">Tile coordinates where the caster launched the projectile.</param>
/// <param name="CasterSlot">0-based actor slot index of the caster, or <c>-1</c> if unassigned.</param>
public readonly record struct ProjectileLaunchOrigin(Vec2i Tile, int CasterSlot);
