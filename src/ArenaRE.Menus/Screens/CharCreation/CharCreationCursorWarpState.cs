namespace ArenaRE;

/// <summary>Tracks classic stacked-menu cursor clamping and post-warp persistence until the pointer moves.</summary>
public struct CharCreationCursorWarpState
{
    /// <summary>Whether a warped cursor position is currently overriding the raw pointer position.</summary>
    public bool HasOverride;
    /// <summary>Warped classic 320x200 cursor coordinate held until the raw pointer moves.</summary>
    public Vec2i OverridePos;
    /// <summary>Raw classic 320x200 cursor coordinate recorded when the warp override was latched.</summary>
    public Vec2i RawPosAtOverride;
    /// <summary>Non-zero key identifying the currently active stacked menu whose bounds are latched.</summary>
    public int ActiveMenuKey;
    /// <summary>Raw classic 320x200 cursor coordinate recorded when the active stacked menu opened.</summary>
    public Vec2i ActiveMenuOpenedRawPos;
}
