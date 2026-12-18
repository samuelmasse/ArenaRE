namespace ArenaRE;

/// <summary>Outcome of bashing a breakable wall flat or locked door.</summary>
public enum CombatBashObjectOutcome
{
    /// <summary>No bashable target stood directly ahead of the player.</summary>
    None = 0,
    /// <summary>Target door lock is magically barred or key/riddle-only and cannot be bashed open.</summary>
    UnbashableLock = 1,
    /// <summary>Rolled bash weapon damage was below the minimum threshold of 6.</summary>
    TooWeak = 2,
    /// <summary>Strength check failed against target toughness.</summary>
    StrengthCheckFailed = 3,
    /// <summary>Breakable flat was smashed and replaced by its broken flat sprite.</summary>
    BrokeFlat = 4,
    /// <summary>Locked door was forced open and its lock record removed.</summary>
    ForcedDoor = 5,
}
