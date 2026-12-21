namespace ArenaRE;

/// <summary>Pending delayed attribute arrow click state during level-up bonus allocation.</summary>
public struct CharSheetAttrDelayState
{
    /// <summary>Pending attribute delta (+1 or -1), or 0 when idle.</summary>
    public int PendingDelta;

    /// <summary>Countdown timer in seconds before applying <see cref="PendingDelta"/>.</summary>
    public double PendingTimer;
}
