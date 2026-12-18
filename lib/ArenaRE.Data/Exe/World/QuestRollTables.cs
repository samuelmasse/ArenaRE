namespace ArenaRE;

/// <summary>Quest ambush chance, amount, size, goal, pay, and rank tables unpacked from the executable.</summary>
public readonly record struct QuestRollTables(
    byte[] AmbushChanceTable,
    byte[] DayExcludedCreatures,
    byte[] QuestAmountsTable,
    byte[] QuestSizesTable,
    byte[] QuestGoalsTable,
    byte[] QuestPayLevels,
    byte[] QuestPayPerDay,
    byte[] QuestRankTable);
