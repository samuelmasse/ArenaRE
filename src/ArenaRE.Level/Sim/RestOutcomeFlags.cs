namespace ArenaRE;

/// <summary>Boolean outcome flags returned by hourly or camp-slice resting steps.</summary>
[Flags]
public enum RestOutcomeFlags : byte
{
    /// <summary>No special rest outcome flags set.</summary>
    None = 0,
    /// <summary>HP, SP (excluding Sorcerer), and Fatigue are fully recovered.</summary>
    FullyRecovered = 1 << 0,
    /// <summary>The active rented tavern room expired during this rest step.</summary>
    RoomExpired = 1 << 1,
    /// <summary>Illegal city loitering alerted city guards.</summary>
    InterruptedByGuard = 1 << 2,
    /// <summary>A random encounter or quest ambush interrupted rest.</summary>
    InterruptedByEncounter = 1 << 3,
    /// <summary>The player died during this rest step.</summary>
    InterruptedByDeath = 1 << 4,
}
