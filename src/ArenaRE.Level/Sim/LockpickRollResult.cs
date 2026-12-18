namespace ArenaRE;

/// <summary>Result of a lockpicking probability calculation and d100 roll.</summary>
public readonly record struct LockpickRollResult(
    bool Succeeded,
    int Chance,
    int Roll);
