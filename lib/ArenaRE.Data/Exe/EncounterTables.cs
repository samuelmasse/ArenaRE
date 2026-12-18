namespace ArenaRE;

/// <summary>Static encounter matrix, spawn chance, NPC generation, and corpse loot tables extracted from ACD.EXE.</summary>
public readonly record struct EncounterTables
{
    public const int MatrixRows = 14;
    public const int MatrixCols = 85;

    public required byte[] EncounterLevelMatrix { get; init; }
    public required byte[] EncounterTable { get; init; }
    public required EncounterEntry[] EncounterEntries { get; init; }
    public required byte[] EncounterChances { get; init; }
    public required byte[] NpcClassChances { get; init; }
    public required byte[] NpcLevelChances { get; init; }
    public required byte[] NpcXpMultipliers { get; init; }
    public required byte[] CorpseLootChances { get; init; }
    public required byte[] LootConditionSteps { get; init; }
    public required byte[] LootConditionPct { get; init; }
    public required byte[] CreatureGoldChances { get; init; }
    public required byte[] NpcBaseArmorPieces { get; init; }
    public required byte[] NpcBonusArmorPieces { get; init; }
    public required byte[] NpcArmorQualityClasses { get; init; }
}
