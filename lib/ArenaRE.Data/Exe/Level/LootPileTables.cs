namespace ArenaRE;

/// <summary>Treasure pile dispatch handlers, drop chances, and condition tables unpacked from the Arena executable.</summary>
public readonly record struct LootPileTables(
    ushort[] GoldByClimate,
    ushort[] GoldRoutineHandlers,
    ushort[] LevelRoutineHandlers,
    byte[] PileChances,
    byte[] PileFineFlags,
    byte[] PileConditionShares);
