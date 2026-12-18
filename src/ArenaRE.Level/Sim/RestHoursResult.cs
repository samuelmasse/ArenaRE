namespace ArenaRE;

/// <summary>Outcome of advancing one hour or 20-minute slice of resting.</summary>
public readonly record struct RestHoursResult(
    int HoursRested,
    int HpGained,
    RestOutcomeFlags Flags,
    RolledEncounterInfo? Encounter,
    RestDreamInfo Dream,
    string? Message)
{
    /// <summary>Gets whether HP, SP (excluding Sorcerer), and Fatigue are fully recovered.</summary>
    public bool IsFullyRecovered => (Flags & RestOutcomeFlags.FullyRecovered) != 0;
    /// <summary>Gets whether the active rented tavern room expired during this rest step.</summary>
    public bool RoomExpired => (Flags & RestOutcomeFlags.RoomExpired) != 0;
    /// <summary>Gets whether illegal city loitering alerted city guards.</summary>
    public bool InterruptedByGuard => (Flags & RestOutcomeFlags.InterruptedByGuard) != 0;
    /// <summary>Gets whether a random encounter or quest ambush interrupted rest.</summary>
    public bool InterruptedByEncounter => (Flags & RestOutcomeFlags.InterruptedByEncounter) != 0;
    /// <summary>Gets whether the player died during this rest step.</summary>
    public bool InterruptedByDeath => (Flags & RestOutcomeFlags.InterruptedByDeath) != 0;
    /// <summary>Gets whether a Main Quest Ria Silmane sleep vision should play after resting.</summary>
    public bool TriggerRiaDream => Dream.Triggered;
}
