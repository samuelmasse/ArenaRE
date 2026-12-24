namespace ArenaRE;

/// <summary>Pending substate clock ticks, tavern bedroom rest countdowns, and field camping state.</summary>
public struct PlayRestTransitionState
{
    /// <summary>Whether returning from a blocking substate must advance one deferred PIT tick.</summary>
    public bool PendingSubstatePitTick;

    /// <summary>Whether returning from a post-rest level-up must run one deferred minute-clock tick.</summary>
    public bool PendingRestClockMinuteTick;

    /// <summary>Remaining bedroom ticks (<c>3..1</c>) before opening the tavern wake-up message box.</summary>
    public int PendingTavernRestStepsRemaining;

    /// <summary>Total hours slept during a pending tavern bedroom rest sequence.</summary>
    public int PendingTavernRestHours;

    /// <summary>Whether the pending tavern rest sequence used fixed-hour countdown mode.</summary>
    public bool PendingTavernRestIsCountdown;

    /// <summary>Whether the player requested interruption of active real-time field camping.</summary>
    public bool ActiveFieldRestInterruptRequested;

    /// <summary>Last evaluated camping/resting legality result.</summary>
    public RestLegalityResult? ActiveCampLegality;

    /// <summary>Active centered rest-progress banner text (<c>FontA</c>, y=20) for Modern overlay compositing.</summary>
    public string? ActiveRestBannerText;

    /// <summary>Approved tavern room hours offered by <see cref="ActivePlayModal.CampRoomHoursConfirm"/>.</summary>
    public int PendingRoomConfirmHours;

    /// <summary>Formatted Yes/No prompt text for <see cref="ActivePlayModal.CampRoomHoursConfirm"/>.</summary>
    public string? PendingRoomConfirmPrompt;

    /// <summary>Cached rest legality for <see cref="ActivePlayModal.CampRoomHoursConfirm"/>.</summary>
    public RestLegalityResult PendingRoomConfirmLegality;
}
