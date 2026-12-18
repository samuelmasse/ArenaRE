namespace ArenaRE;

/// <summary>Monster physical 256-scale attributes, resistance flags, special chance, and weapon material gate.</summary>
public readonly record struct CreatureAttributes(
    byte Str,
    byte Agi,
    byte Spd,
    ushort SpellFlags,
    int SpecialChance,
    int MinWeaponMaterial);
