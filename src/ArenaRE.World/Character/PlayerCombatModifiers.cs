namespace ArenaRE;

/// <summary>Derived combat modifiers computed from 256-scale character attributes.</summary>
public readonly record struct PlayerCombatModifiers(
    int DamageMod,
    int AttackMod,
    int DefenceMod,
    int AgilityMod,
    int SpeedMod,
    int LuckMod);
