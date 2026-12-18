namespace ArenaRE;

/// <summary>Holds short-lived cross-screen framebuffer and resume handoff payloads between classic menu states.</summary>
[App]
public class AppScreenHandoffState
{
    private bool skipHudBarsOnNextResume;
    private int? pendingPostLevelUpFatigueRestore;
    private byte[]? pendingResumeTopOverlayPixels;
    private byte[]? pendingSaveLoadResumePixels;
    private byte[]? pendingShopEntryHoldPixels;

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
}
