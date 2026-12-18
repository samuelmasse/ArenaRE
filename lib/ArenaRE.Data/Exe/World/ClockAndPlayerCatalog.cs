namespace ArenaRE;

/// <summary>Time-of-day labels, rest regeneration bonuses, item weight formats, generic potion label, and level tiers.</summary>
public readonly record struct ClockAndPlayerCatalog(
    string[] TimeOfDayPeriodLabels,
    sbyte[] RegenKindBonuses,
    ushort[] QuarterWeightWords,
    string[] QuarterWeightStrings,
    string PotionGenericName,
    LevelTierTables LevelTiers);
