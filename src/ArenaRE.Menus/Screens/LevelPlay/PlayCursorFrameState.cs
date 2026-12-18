namespace ArenaRE;

/// <summary>Per-tick viewport cursor, shaken-cursor cache, and HUD bar cursor visibility flags.</summary>
public struct PlayCursorFrameState
{
    /// <summary>Whether at least one 3D gameplay frame has been captured into <c>WorldHudNoCursorPixels</c>.</summary>
    public bool HasRenderedWorldFrame;

    /// <summary>Whether a shaken viewport cursor frame is cached for fast re-presentation.</summary>
    public bool HasShakenViewportCursorFrame;

    /// <summary>Cursor coordinate used to produce the cached shaken viewport frame.</summary>
    public Vec2i LastShakenCursorPos;

    /// <summary>Cursor region index used to produce the cached shaken viewport frame.</summary>
    public int LastShakenCursorRegion;

    /// <summary>Whether airborne movement suppressed viewport cursor rendering on the last tick.</summary>
    public bool LastTickSuppressViewportCursor;

    /// <summary>Whether cursor overlay rendering is suppressed until the next 3D gameplay tick.</summary>
    public bool SuppressCursorUntilNextTick;

    /// <summary>Whether the bottom HUD arrow cursor remained painted on VRAM from a grounded tick.</summary>
    public bool BarCursorShown;

    /// <summary>Screen position of the persistent HUD bar arrow cursor.</summary>
    public Vec2i BarCursorPos;
}
