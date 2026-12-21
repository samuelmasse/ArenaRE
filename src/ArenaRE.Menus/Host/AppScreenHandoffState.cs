namespace ArenaRE;

/// <summary>Holds short-lived cross-screen framebuffer and resume handoff payloads between classic menu states.</summary>
[App]
public class AppScreenHandoffState
{
    private bool skipHudBarsOnNextResume;
    private int? pendingPostLevelUpFatigueRestore;
    private int? pendingPostLevelUpSpRestore;
    private byte[]? pendingResumeTopOverlayPixels;
    private byte[]? pendingSaveLoadResumePixels;
    private byte[]? pendingShopEntryHoldPixels;
    private bool redrawHudOnSkipFadeInResume;
    private TravelMapCursorHandoff? pendingTravelCursorHandoff;

    /// <summary>Gets or sets whether the next gameplay resume skips redrawing HUD bars.</summary>
    public bool SkipHudBarsOnNextResume
    {
        get => skipHudBarsOnNextResume;
        set => skipHudBarsOnNextResume = value;
    }

    /// <summary>Gets or sets the saved fatigue value to restore after completing a level-up screen.</summary>
    public int? PendingPostLevelUpFatigueRestore
    {
        get => pendingPostLevelUpFatigueRestore;
        set => pendingPostLevelUpFatigueRestore = value;
    }

    /// <summary>Gets or sets the saved spell-point value to restore after completing a level-up screen.</summary>
    public int? PendingPostLevelUpSpRestore
    {
        get => pendingPostLevelUpSpRestore;
        set => pendingPostLevelUpSpRestore = value;
    }

    /// <summary>Gets or sets preserved top-viewport pixels returned from spellmaker or shop overlays.</summary>
    public byte[]? PendingResumeTopOverlayPixels
    {
        get => pendingResumeTopOverlayPixels;
        set => pendingResumeTopOverlayPixels = value;
    }

    /// <summary>Gets or sets preserved load/save banner pixels held until the next 3D gameplay frame renders.</summary>
    public byte[]? PendingSaveLoadResumePixels
    {
        get => pendingSaveLoadResumePixels;
        set => pendingSaveLoadResumePixels = value;
    }

    /// <summary>Gets or sets preserved pre-flip pixels held during shop entry palette setup.</summary>
    public byte[]? PendingShopEntryHoldPixels
    {
        get => pendingShopEntryHoldPixels;
        set => pendingShopEntryHoldPixels = value;
    }

    /// <summary>Gets or sets whether a skip-fade gameplay resume must refresh the classic HUD panel and bars.</summary>
    public bool RedrawHudOnSkipFadeInResume
    {
        get => redrawHudOnSkipFadeInResume;
        set => redrawHudOnSkipFadeInResume = value;
    }

    /// <summary>Gets or sets optional cursor save-under and Y restoration state across a travel-map transition.</summary>
    public TravelMapCursorHandoff? PendingTravelCursorHandoff
    {
        get => pendingTravelCursorHandoff;
        set => pendingTravelCursorHandoff = value;
    }
}
