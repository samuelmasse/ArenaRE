namespace ArenaRE;

/// <summary>Keyed working-directory companion maps (IN*.0x, RE*.0x, WILD001..004.0x) for a DOS save slot.</summary>
public readonly record struct DosCompanionWorkingMaps(
    IReadOnlyDictionary<string, byte[]>? TavernRooms,
    IReadOnlyDictionary<string, byte[]>? RepairJobs,
    IReadOnlyDictionary<string, byte[]>? WildBlocks)
{
    /// <summary>Gets whether any keyed companion map contains entries.</summary>
    public bool HasAny =>
        (TavernRooms is { Count: > 0 })
        || (RepairJobs is { Count: > 0 })
        || (WildBlocks is { Count: > 0 });
}
