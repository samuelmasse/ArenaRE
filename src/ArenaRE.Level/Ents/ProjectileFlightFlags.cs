namespace ArenaRE;

/// <summary>Behavior and lifecycle bitflags for an active projectile Ent.</summary>
[Flags]
public enum ProjectileFlightFlags : byte
{
    None = 0,
    IsLightMissile = 1 << 0,
    IsArrow = 1 << 1,
    Explodes = 1 << 2,
    IsCreatureShot = 1 << 3,
    IsDetonating = 1 << 4,
    JustLaunched = 1 << 5,
}
