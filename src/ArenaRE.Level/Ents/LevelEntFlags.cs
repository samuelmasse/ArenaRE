namespace ArenaRE;

/// <summary>Bitflags carried by live Ents in <see cref="LevelEntArena"/>.</summary>
[Flags]
public enum LevelEntFlags
{
    None = 0,
    Solid = 1 << 0,
    EmitsLight = 1 << 1,
    Hostile = 1 << 2,
    Dead = 1 << 3,
    Animated = 1 << 4,
    Paralyzed = 1 << 5,
    Silenced = 1 << 6,
    Invisible = 1 << 7,
    SeeInvisible = 1 << 8,
    Shopkeeper = 1 << 9,
    Guard = 1 << 10,
    Surrendered = 1 << 11,
    Alerted = 1 << 12,
    Undead = 1 << 13,
    Humanoid = 1 << 14,
    Female = 1 << 15,
    ProjectileFromPlayer = 1 << 16,
    Flying = 1 << 17,
    Resurrectable = 1 << 18,
    EffectFlat = 1 << 19,
    Busy = 1 << 20,
    Mirror = 1 << 21,
    Greeted = 1 << 22,
}
