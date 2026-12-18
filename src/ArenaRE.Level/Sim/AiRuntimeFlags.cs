namespace ArenaRE;

/// <summary>Boolean runtime flags shared across level AI services.</summary>
[Flags]
public enum AiRuntimeFlags : byte
{
    /// <summary>No flags set.</summary>
    None = 0,
    /// <summary>Scheduled city guard arrival was triggered by a murder.</summary>
    PendingGuardIsMurder = 0b0000_0001,
    /// <summary>At least one living hostile actor is within melee reach.</summary>
    HostileClose = 0b0000_0010,
    /// <summary>A city crime alert is active, causing townsfolk to flee.</summary>
    CrimeAlertActive = 0b0000_0100,
    /// <summary>Scripted or random encounter spawning is temporarily locked.</summary>
    EncounterLocked = 0b0000_1000,
    /// <summary>Night flag carried from the last encounter odds evaluation.</summary>
    LastNightFlag = 0b0001_0000,
}
