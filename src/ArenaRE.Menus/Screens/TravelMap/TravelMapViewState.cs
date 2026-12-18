namespace ArenaRE;

/// <summary>Active travel map screen phase, selected province, hovered settlement, blink counter, and cursor.</summary>
public struct TravelMapViewState
{
    /// <summary>Active travel map screen phase.</summary>
    public TravelPhase Phase;
    /// <summary>Selected province index (0..8), or -1 when on the world map.</summary>
    public int SelectedProvince;
    /// <summary>Hovered province index (0..8) on the world map, or -1.</summary>
    public int HoveredProvince;
    /// <summary>Currently hovered settlement/dungeon slot index on the province map.</summary>
    public int HoveredLocationIdx;
    /// <summary>Incrementing 12 Hz blink counter driving <c>MAPBLINK.CIF</c> visibility.</summary>
    public int BlinkCounter;
    /// <summary>Accumulated fractional blink timer in seconds.</summary>
    public double BlinkTimer;
    /// <summary>Classic 320x200 mouse cursor coordinate.</summary>
    public Vec2i CursorPos;
    /// <summary>Indoor travel override flag set when exiting a dungeon via stairs.</summary>
    public bool AllowIndoorOverride;
}
