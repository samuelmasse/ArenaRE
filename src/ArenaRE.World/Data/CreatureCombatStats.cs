namespace ArenaRE;

/// <summary>Monster level, hit point range, melee damage range, and XP award values.</summary>
public readonly record struct CreatureCombatStats(
    int Level,
    int MinHp,
    int MaxHp,
    int MinDmg,
    int MaxDmg,
    uint BaseXp,
    int XpPerHp);
