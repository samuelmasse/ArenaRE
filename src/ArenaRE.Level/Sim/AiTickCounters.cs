namespace ArenaRE;

/// <summary>Mutable tick counters, active slot counts, and guard arrival timer shared across AI services.</summary>
public struct AiTickCounters
{
    /// <summary>3D loop frame counter controlling monster walk-frame parity.</summary>
    public int AiTick;

    /// <summary>Cooldown ticks between actor vocalizations.</summary>
    public int VocalCooldownTicks;

    /// <summary>Calm timer in ticks overriding invisibility peace checks.</summary>
    public int CalmTimerTicks;

    /// <summary>Number of currently active alerted creature slots (0..8).</summary>
    public int ActiveCreatureCount;

    /// <summary>Count of occupied townsfolk actor slots (0..15).</summary>
    public int DosPeopleActiveCount;

    /// <summary>Count of occupied creature actor slots (0..8).</summary>
    public int DosCreaturesActiveCount;

    /// <summary>Creature type ID latched from the first active creature slot.</summary>
    public int DosSlot0CreatureType;

    /// <summary>Remaining ticks before scheduled city guards arrive.</summary>
    public int PendingGuardDelayTicks;

    /// <summary>Count of living non-surrendered creature slots latched at the start of the most recent AI tick.</summary>
    public int LatchedNearCreatureCount;
}
