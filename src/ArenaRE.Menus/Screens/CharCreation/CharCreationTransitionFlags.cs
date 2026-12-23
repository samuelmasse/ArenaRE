namespace ArenaRE;

/// <summary>Screen fade, cleared-VRAM palette hold, and post-dissolve callback flags.</summary>
public struct CharCreationTransitionFlags
{
    /// <summary>Hides the foreground prompt during an initial palette upload.</summary>
    public bool HideInitialMenuDuringFade;
    /// <summary>Renders only the clean backdrop during a cross-stage fade out.</summary>
    public bool FadeBackdropOnly;
    /// <summary>Clears VRAM after uploading a new palette before dissolving in.</summary>
    public bool HoldClearedPaletteVram;
    /// <summary>Draws the racial sheet background during the pre-stat-roll black hold.</summary>
    public bool ShowSheetBgDuringBlackHold;
    /// <summary>Remaining seconds for a second 3-retrace palette upload wait.</summary>
    public double SecondPaletteWaitTimer;
    /// <summary>Callback invoked immediately after the active pixel dissolve completes.</summary>
    public Action? PendingAfterDissolve;
    /// <summary>Callback invoked immediately after <see cref="SecondPaletteWaitTimer"/> expires.</summary>
    public Action? PendingAfterSecondPaletteWait;
    /// <summary>Classic stacked-menu cursor clamp and post-warp persistence state.</summary>
    public CharCreationCursorWarpState CursorWarp;
}
