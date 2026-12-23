namespace ArenaRE;

/// <summary>Temporary post-modal and shop-resume cursor override state for <see cref="LevelInputController"/>.</summary>
public struct LevelInputOverrideState
{
    public (Vec2i OverridePos, Vec2i RawPosAtOverride)? PendingCursorOverride;
    public (WorldClock Clock, Vec2i? SavedPos)? ArmedShopResume;
    public (Vec2i SavedPos, int SavedRegion, Vec2i RawExitPos, bool HoldThroughFirstTick)? ViewCenterCursorHold;
}
