namespace ArenaRE;

/// <summary>Optional engine overrides and raw block overrides supplied when building a save snapshot.</summary>
public readonly record struct WorldSaveExtras(
    ushort? LevelFlags,
    IReadOnlyList<MifLock>? Locks,
    IReadOnlyList<MifTrigger>? Triggers,
    byte[]? CreatureRecords,
    byte[]? FloorPiles,
    byte[]? SpellTimers,
    DosCompanionFiles? Companions,
    WorldSaveExtendedState? Extended)
{
    /// <summary>Creates save extras without extended live engine view or runtime actor overrides.</summary>
    public WorldSaveExtras(
        ushort? levelFlags,
        IReadOnlyList<MifLock>? locks,
        IReadOnlyList<MifTrigger>? triggers,
        byte[]? creatureRecords,
        byte[]? floorPiles,
        byte[]? spellTimers,
        DosCompanionFiles? companions)
        : this(levelFlags, locks, triggers, creatureRecords, floorPiles, spellTimers, companions, null) { }
}
