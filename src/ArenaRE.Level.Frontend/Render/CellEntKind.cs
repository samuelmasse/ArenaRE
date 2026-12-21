namespace ArenaRE;

/// <summary>Category of an Ent bucketed into a 128x128 spatial cell linked list for 3D rendering.</summary>
public enum CellEntKind : byte
{
    /// <summary>Static map flat or one-shot visual effect flat.</summary>
    StaticFlat = 0,
    /// <summary>Creature, townsfolk, guard, or humanoid actor.</summary>
    Actor = 1,
    /// <summary>Post-step active spell or arrow projectile.</summary>
    Projectile = 2,
    /// <summary>Interactive loot pile, key, or chest.</summary>
    LootPile = 3,
    /// <summary>Launch-tick projectile bucketed at its caster tile before actors.</summary>
    ProjectilePreLaunch = 4,
    /// <summary>Stale outdoor actor still present in the column list on frame 0 of an interior.</summary>
    StaleCarryoverActor = 5,
}
