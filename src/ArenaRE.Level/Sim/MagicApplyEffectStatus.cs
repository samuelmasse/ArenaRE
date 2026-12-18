namespace ArenaRE;

/// <summary>Allocation status returned when applying a dual-phase active effect slot.</summary>
public enum MagicApplyEffectStatus : byte
{
    /// <summary>Effect was refused because the target was invalid or dead.</summary>
    Refused = 0,

    /// <summary>Non-stackable effect flag was already active on the target.</summary>
    AlreadyActive = 1,

    /// <summary>Instant death flag was applied without allocating a timed slot.</summary>
    FlagOnly = 2,

    /// <summary>Dual-phase active effect slot was allocated and snapshotted.</summary>
    Applied = 3,
}
