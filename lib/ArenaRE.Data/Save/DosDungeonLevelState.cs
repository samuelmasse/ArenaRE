namespace ArenaRE;

/// <summary>Decoded 450-byte dungeon level state record from STATES.00..09.</summary>
public readonly record struct DosDungeonLevelState(List<MifTrigger> Triggers, List<MifLock> Locks);
