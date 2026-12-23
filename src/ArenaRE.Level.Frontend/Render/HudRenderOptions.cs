namespace ArenaRE;

/// <summary>Per-call layer toggles and optional camera tile supplied to <see cref="LevelClassicHudRenderer"/>.</summary>
public readonly record struct HudRenderOptions(
    bool DrawCursor,
    bool DrawPanelAndBars,
    bool DrawCompass,
    bool DrawPartyFaces,
    Vec2i? PrePhysicsCameraTile,
    bool DrawEffectMessage,
    bool DrawHudMessage)
{
    /// <summary>Renders all HUD layers including cursor, panel, bars, compass, and party faces.</summary>
    public static HudRenderOptions Full => new(true, true, true, true, null, true, true);

    /// <summary>Renders live viewport overlays and compass without cursor or bottom panel.</summary>
    public static HudRenderOptions OverlaysOnly => new(false, false, true, true, null, true, true);

    /// <summary>Renders live viewport overlays and compass without cursor, bottom panel, or bottom effect message.</summary>
    public static HudRenderOptions OverlaysOnlyNoEffectMessage => new(false, false, true, true, null, false, true);

    /// <summary>Renders live viewport overlays without compass, cursor, or bottom panel.</summary>
    public static HudRenderOptions OverlaysNoCompass => new(false, false, false, true, null, true, true);

    /// <summary>Renders pre-riddle viewport overlays without compass, top HUD message, or bottom effect message.</summary>
    public static HudRenderOptions OverlaysForRiddle => new(false, false, false, true, null, false, false);

    /// <summary>Renders live viewport overlays using an explicit pre-physics camera tile for effect suppression.</summary>
    public static HudRenderOptions OverlaysAtTile(Vec2i tile) => new(false, false, true, true, tile, true, true);

    /// <summary>Renders live viewport overlays at <paramref name="tile"/> without the bottom status effect message.</summary>
    public static HudRenderOptions OverlaysAtTileNoEffectMessage(Vec2i tile) => new(false, false, true, true, tile, false, true);

    /// <summary>Renders live viewport overlays at <paramref name="tile"/> without party companion portraits.</summary>
    public static HudRenderOptions OverlaysAtTileNoPartyFaces(Vec2i tile) => new(false, false, true, false, tile, true, true);

    /// <summary>Renders live viewport overlays at <paramref name="tile"/> without party portraits or bottom effect message.</summary>
    public static HudRenderOptions OverlaysAtTileNoPartyFacesOrEffectMessage(Vec2i tile) =>
        new(false, false, true, false, tile, false, true);
}
