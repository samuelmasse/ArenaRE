namespace ArenaRE;

/// <summary>Quest store exclusions, odds, ambush rows, and nearby-square tables unpacked from the executable.</summary>
public readonly record struct QuestMiscTables(
    byte[] ExcludedStoreKinds,
    byte[] CompletionTextTable,
    byte[] OddsTableDefault,
    byte[] OddsTableSize7,
    byte[] DailyStageTextOffsets,
    byte[] AmbushRowTable,
    ushort[] NearbySquareDeltas,
    byte[] AmbushTable);
