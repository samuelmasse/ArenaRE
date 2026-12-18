namespace ArenaRE;

/// <summary>Derived stamina and saving-throw tier bytes computed from attributes and character level.</summary>
public readonly record struct PlayerSavingThrowTiers(
    int MaxFatigue,
    byte AttrSumWilEnd,
    byte AttrSumStrInt,
    byte TierA1,
    byte TierA2,
    byte TierA3,
    byte TierB,
    byte TierC);
