namespace ArenaRE;

/// <summary>Quest slot lifecycle state encoded in bits 6..7 of quest flags.</summary>
public enum QuestKind : byte
{
    /// <summary>Unused/free slot.</summary>
    Free = 0,

    /// <summary>Accepted active quest.</summary>
    Active = 1,

    /// <summary>Generated quest awaiting offer acceptance.</summary>
    Offered = 2,

    /// <summary>Failed quest retained for 100 days in Palace scolding history.</summary>
    Failed = 3,
}
