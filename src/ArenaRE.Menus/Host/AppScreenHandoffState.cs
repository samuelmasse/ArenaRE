namespace ArenaRE;

/// <summary>Holds short-lived cross-screen framebuffer and resume handoff payloads between classic menu states.</summary>
[App]
public class AppScreenHandoffState
{
    private const byte FlagSkipHudBars = 1;
    private const byte FlagRedrawHudOnSkipFadeIn = 2;
    private const byte FlagPreserveHudPortrait = 4;
    private const byte FlagFullScreenLoadSaveBanner = 8;
    private const byte FlagFullScreenNpcTalkReply = 16;
    private const byte FlagPreserveWaterCache = 32;
    private const byte FlagPreserveInGameLoadQuirks = 64;
    private const byte FlagHoldCursorUntilNextTick = 128;

    private byte resumeHudFlags;
    private ushort carriedEditBlink;
    private int? pendingPostLevelUpFatigueRestore;
    private int? pendingPostLevelUpSpRestore;
    private byte[]? pendingResumeTopOverlayPixels;
    private byte[]? pendingSaveLoadResumePixels;
    private (Vec2i Pos, int Region)? pendingSaveLoadResumeCursor;
    private byte[]? pendingShopEntryHoldPixels;
    private byte[]? pendingNpcTalkDissolveFromPixels;
    private TravelMapCursorHandoff? pendingTravelCursorHandoff;
    private TravelHotkeyTailFrame? pendingTravelHotkeyTail;

    /// <summary>Gets or sets the carried classic inline-edit blink counter across subscreens.</summary>
    public ushort CarriedEditBlink
    {
        get => carriedEditBlink;
        set => carriedEditBlink = value;
    }

    /// <summary>Gets or sets whether the next gameplay resume skips redrawing HUD bars.</summary>
    public bool SkipHudBarsOnNextResume
    {
        get => (resumeHudFlags & FlagSkipHudBars) != 0;
        set => resumeHudFlags = value ? (byte)(resumeHudFlags | FlagSkipHudBars) : (byte)(resumeHudFlags & ~FlagSkipHudBars);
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

    /// <summary>Gets or sets the pre-Options viewport cursor drawn over the classic Save/Load resume banner.</summary>
    public (Vec2i Pos, int Region)? PendingSaveLoadResumeCursor
    {
        get => pendingSaveLoadResumeCursor;
        set => pendingSaveLoadResumeCursor = value;
    }

    /// <summary>Gets or sets preserved pre-flip pixels held during shop entry palette setup.</summary>
    public byte[]? PendingShopEntryHoldPixels
    {
        get => pendingShopEntryHoldPixels;
        set => pendingShopEntryHoldPixels = value;
    }

    /// <summary>Gets or sets preserved pre-click VRAM pixels used as the classic NPC dialogue dissolve source.</summary>
    public byte[]? PendingNpcTalkDissolveFromPixels
    {
        get => pendingNpcTalkDissolveFromPixels;
        set => pendingNpcTalkDissolveFromPixels = value;
    }

    /// <summary>Gets or sets whether a skip-fade gameplay resume must refresh the classic HUD panel and bars.</summary>
    public bool RedrawHudOnSkipFadeInResume
    {
        get => (resumeHudFlags & FlagRedrawHudOnSkipFadeIn) != 0;
        set => resumeHudFlags = value
            ? (byte)(resumeHudFlags | FlagRedrawHudOnSkipFadeIn)
            : (byte)(resumeHudFlags & ~FlagRedrawHudOnSkipFadeIn);
    }

    /// <summary>Gets or sets whether the next gameplay resume keeps the cached HUD portrait condition icon unless already dirty.</summary>
    public bool PreserveHudPortraitOnNextResume
    {
        get => (resumeHudFlags & FlagPreserveHudPortrait) != 0;
        set => resumeHudFlags = value
            ? (byte)(resumeHudFlags | FlagPreserveHudPortrait)
            : (byte)(resumeHudFlags & ~FlagPreserveHudPortrait);
    }

    /// <summary>Gets or sets whether the next subscreen resume preserves the shaded outdoor water cache (Automap).</summary>
    public bool PreserveWaterCacheOnNextResume
    {
        get => (resumeHudFlags & FlagPreserveWaterCache) != 0;
        set => resumeHudFlags = value
            ? (byte)(resumeHudFlags | FlagPreserveWaterCache)
            : (byte)(resumeHudFlags & ~FlagPreserveWaterCache);
    }

    /// <summary>Gets or sets whether the classic Load/Save disk-access banner centers across the full 200-pixel screen height.</summary>
    public bool UseFullScreenLoadSaveBanner
    {
        get => (resumeHudFlags & FlagFullScreenLoadSaveBanner) != 0;
        set => resumeHudFlags = value
            ? (byte)(resumeHudFlags | FlagFullScreenLoadSaveBanner)
            : (byte)(resumeHudFlags & ~FlagFullScreenLoadSaveBanner);
    }

    /// <summary>Gets or sets whether classic NPC dialogue reply boxes center across the full 200-pixel screen height.</summary>
    public bool UseFullScreenNpcTalkReply
    {
        get => (resumeHudFlags & FlagFullScreenNpcTalkReply) != 0;
        set => resumeHudFlags = value
            ? (byte)(resumeHudFlags | FlagFullScreenNpcTalkReply)
            : (byte)(resumeHudFlags & ~FlagFullScreenNpcTalkReply);
    }

    /// <summary>Gets or sets whether the next save-slot load originated in-game under Classic UI.</summary>
    public bool PreserveClassicInGameLoadQuirks
    {
        get => (resumeHudFlags & FlagPreserveInGameLoadQuirks) != 0;
        set => resumeHudFlags = value
            ? (byte)(resumeHudFlags | FlagPreserveInGameLoadQuirks)
            : (byte)(resumeHudFlags & ~FlagPreserveInGameLoadQuirks);
    }

    /// <summary>Gets or sets whether the next skip-fade gameplay resume holds the saved cursor until the next 3D tick.</summary>
    public bool HoldCursorUntilNextTickOnResume
    {
        get => (resumeHudFlags & FlagHoldCursorUntilNextTick) != 0;
        set => resumeHudFlags = value
            ? (byte)(resumeHudFlags | FlagHoldCursorUntilNextTick)
            : (byte)(resumeHudFlags & ~FlagHoldCursorUntilNextTick);
    }

    /// <summary>Gets or sets optional cursor save-under and Y restoration state across a travel-map transition.</summary>
    public TravelMapCursorHandoff? PendingTravelCursorHandoff
    {
        get => pendingTravelCursorHandoff;
        set => pendingTravelCursorHandoff = value;
    }

    /// <summary>Gets or sets the optional cleared world tail frame drawn after hotkey travel-map departure.</summary>
    public TravelHotkeyTailFrame? PendingTravelHotkeyTail
    {
        get => pendingTravelHotkeyTail;
        set => pendingTravelHotkeyTail = value;
    }
}
