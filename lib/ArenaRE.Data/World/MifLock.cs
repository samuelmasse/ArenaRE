namespace ArenaRE;

/// <summary>Locked door coordinate and lock level (0..10) parsed from a .MIF LOCK chunk.</summary>
public readonly record struct MifLock(int X, int Y, int LockLevel);
