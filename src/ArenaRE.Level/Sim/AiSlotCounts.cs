namespace ArenaRE;

/// <summary>Mutable active actor slot counts and slot-0 creature type latched across AI services.</summary>
public struct AiSlotCounts
{
    /// <summary>Number of currently active alerted creature slots (0..8).</summary>
    public int ActiveCreatureCount;

    /// <summary>Count of occupied townsfolk actor slots (0..15).</summary>
    public int DosPeopleActiveCount;

    /// <summary>Count of occupied creature actor slots (0..8).</summary>
    public int DosCreaturesActiveCount;

    /// <summary>Creature type ID latched from the first active creature slot.</summary>
    public int DosSlot0CreatureType;

    /// <summary>Count of living non-surrendered creature slots latched at the start of the most recent AI tick.</summary>
    public int LatchedNearCreatureCount;
}
