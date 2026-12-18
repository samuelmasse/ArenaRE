namespace ArenaRE;

/// <summary>Projectile and transient effect-flat ECS components in <see cref="LevelEntArena"/>.</summary>
[Components]
public interface ILevelProjectileComponents
{
    int ProjectileSlot { get; set; }
    int SpellId { get; set; }
    ProjectileLaunchOrigin LaunchOrigin { get; set; }
    ProjectileFlight ProjectileFlight { get; set; }
    int EffectOwnerSlot { get; set; }
}
