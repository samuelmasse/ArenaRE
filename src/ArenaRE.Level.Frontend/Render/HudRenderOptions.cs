namespace ArenaRE;

/// <summary>Per-call layer toggles and optional camera tile supplied to <see cref="LevelClassicHudRenderer"/>.</summary>
public readonly record struct HudRenderOptions(
    bool DrawCursor,
    bool DrawPanelAndBars,
    bool DrawCompass,
    Vec2i? PrePhysicsCameraTile)
{
    /// <summary>Renders all HUD layers including cursor, panel, bars, and compass.</summary>
    public static HudRenderOptions Full => new(true, true, true, null);

    /// <summary>Renders live viewport overlays and compass without cursor or bottom panel.</summary>
    public static HudRenderOptions OverlaysOnly => new(false, false, true, null);

    /// <summary>Renders live viewport overlays without compass, cursor, or bottom panel.</summary>
    public static HudRenderOptions OverlaysNoCompass => new(false, false, false, null);

    /// <summary>Renders live viewport overlays using an explicit pre-physics camera tile for effect suppression.</summary>
    public static HudRenderOptions OverlaysAtTile(Vec2i tile) => new(false, false, true, tile);
}
