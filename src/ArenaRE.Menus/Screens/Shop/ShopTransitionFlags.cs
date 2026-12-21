namespace ArenaRE;

/// <summary>Transition and backdrop flags tracking holds, lingering haggle strips, and Spellmaker visits.</summary>
public struct ShopTransitionFlags
{
    /// <summary>Whether <see cref="ShopTransitionBuffers.TransitionPixels"/> is currently presented directly.</summary>
    public bool UseTransitionPixels;

    /// <summary>Whether the raw frozen interior backdrop is held during initial entry palette setup.</summary>
    public bool ShowRawBackdropDuringHold;

    /// <summary>Optional lingering <c>YESNO.IMG</c> or <c>NEGOTBUT.IMG</c> strip retained after a classic haggle round.</summary>
    public string? LingeringHaggleButtonsImg;

    /// <summary>Whether the player entered Spellmaker during this building visit.</summary>
    public bool VisitedSpellmaker;

    /// <summary>Whether a frozen 3D interior backdrop was captured on shop entry.</summary>
    public bool HasBackdrop;

    /// <summary>Whether a pre-flip entry hold snapshot was provided via <see cref="AppScreenHandoffState"/>.</summary>
    public bool HasEntryHoldPixels;

    /// <summary>Whether player vitals or active quest faces changed and require a HUD redraw upon exiting the shop.</summary>
    public bool HudDirtyOnExit;

    /// <summary>Whether deferred tavern shop-profile rolling still needs to execute after entry talk quests finish.</summary>
    public bool PendingTavernProfileRoll;
}
