namespace ArenaRE;

/// <summary>Pre-tick projectile position and animation frame snapshot for Modern 3D rendering.</summary>
public readonly record struct ProjectileFrameSnapshot(
    EntMutIdx Ent,
    Vec3i Position,
    int AnimFrame,
    int FlatIndex,
    int SpellId,
    int AnimTimer,
    bool IsInvisible,
    int ProjectileSlot,
    bool HasLaunchOrigin,
    int LaunchCasterSlot);
