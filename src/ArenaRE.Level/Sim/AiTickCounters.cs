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

    /// <summary>Remaining ticks before scheduled city guards arrive.</summary>
    public int PendingGuardDelayTicks;

    /// <summary>Active actor slot occupancy counts and latched slot-0 creature type.</summary>
    public AiSlotCounts Slots;
}
