namespace ArenaRE;

/// <summary>XP group scaling, lockpick divisor, and allowed equipment lists for a humanoid enemy class.</summary>
public readonly record struct HumanoidClassSkills(
    int XpGroupIndex,
    byte XpMultiplier,
    byte LockpickDivisor,
    IReadOnlyList<byte> AllowedWeapons,
    IReadOnlyList<byte> AllowedShields);
