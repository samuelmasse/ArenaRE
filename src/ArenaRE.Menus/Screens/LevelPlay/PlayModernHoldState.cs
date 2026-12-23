namespace ArenaRE;

/// <summary>Per-tick classic VRAM hold flags and pre-physics tile state for Modern Classic-UI presentation.</summary>
public struct PlayModernHoldState
{
    /// <summary>Whether <c>WorldHudNoCursorPixels</c> holds an opaque 2D screen until the next tick.</summary>
    public bool HoldOpaqueVramUntilNextTick;

    /// <summary>Whether <c>WorldHudNoCursorPixels</c> holds a post-dismiss modal overlay until the next tick.</summary>
    public bool HoldModalOverlayUntilNextTick;

    /// <summary>Whether the 3D viewport stays blank while live HUD overlays still draw until the next tick.</summary>
    public bool HoldBlankViewportWithOverlaysUntilNextTick;

    /// <summary>Whether an opaque saved VRAM restore (e.g. post-dream rest backdrop) stays active across a modal/dissolve.</summary>
    public bool HoldOpaqueVramDuringModal;

    /// <summary>Pre-physics camera tile captured on the last gameplay tick for effect-message suppression.</summary>
    public Vec2i? LastPrePhysicsTile;
}
