namespace ArenaRE;

/// <summary>Outcome of attempting to enter a *MENU building doorway.</summary>
public enum BuildingEntryOutcome
{
    /// <summary>Building was open and entered normally.</summary>
    Entered = 0,
    /// <summary>Closed building was broken into via Open spell, lockpick, or armed break-in flag.</summary>
    BrokenIn = 1,
    /// <summary>Palace was closed for the night.</summary>
    PalaceClosedMessage = 2,
    /// <summary>Door was locked and lock difficulty message was shown without pilfering armed.</summary>
    LockedMessageShown = 3,
    /// <summary>Lockpick attempt failed and was not witnessed.</summary>
    LockpickFailed = 4,
    /// <summary>Failed lockpick was witnessed and city guards were alerted.</summary>
    GuardsCalled = 5,
}
