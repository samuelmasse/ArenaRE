namespace ArenaRE;

/// <summary>Raw binary engine, game-state, creature, floor-pile, and spell-timer blocks stored in a DOS save slot.</summary>
public readonly record struct DosSaveRuntimeBlocks(
    byte[] EngineLevelState,
    byte[] DecryptedGameState,
    byte[] CreatureRecords,
    byte[] FloorPiles,
    byte[] SpellTimers);
