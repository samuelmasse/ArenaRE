namespace ArenaRE;

/// <summary>Widescreen pointer and inspect tracking state for Modern Renderer + Classic UI gameplay.</summary>
public struct LevelInputWidescreenState
{
    public Vec2i ViewportPos;
    public Vec2i RegionPos;
    public Vec2i LastInspectViewportPos;
    public bool IsWidescreen;
    public bool LastInspectInCenterRegion;
}

/// <summary>Temporary post-modal and shop-resume cursor override state for <see cref="LevelInputController"/>.</summary>
public struct LevelInputOverrideState
{
    public (Vec2i OverridePos, Vec2i RawPosAtOverride)? PendingCursorOverride;
    public (WorldClock Clock, Vec2i? SavedPos)? ArmedShopResume;
    public (Vec2i SavedPos, int SavedRegion, Vec2i RawExitPos, bool HoldThroughFirstTick)? ViewCenterCursorHold;
}

/// <summary>Modifier, swing sector, widescreen pointer, cursor override, and recent HUD action state.</summary>
public struct LevelInputActionState
{
    public bool ShiftHeld;
    public bool LastInteractWasMouseClick;
    public bool LastUiActionWasHudBarClick;
    public int LastSwingSector;
    public uint HotkeyLatchedMask;
    public LevelInputWidescreenState Widescreen;
    public LevelInputOverrideState Overrides;
}
