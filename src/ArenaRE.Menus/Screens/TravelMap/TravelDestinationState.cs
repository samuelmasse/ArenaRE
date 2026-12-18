namespace ArenaRE;

/// <summary>Currently selected fast-travel destination and computed route summary.</summary>
public struct TravelDestinationState
{
    /// <summary>Whether a valid destination is currently chosen and blinking.</summary>
    public bool Chosen;
    /// <summary>Whether the player selected the current settlement from surrounding wilderness.</summary>
    public bool HereClicked;
    /// <summary>Selected destination province index (0..8), or -1 when unchosen.</summary>
    public int Province;
    /// <summary>Selected destination location slot index (0..47), or -1 when unchosen.</summary>
    public int LocationIdx;
    /// <summary>Canonical destination location kind (city, town, village, or dungeon).</summary>
    public int Kind;
    /// <summary>Display name of the chosen destination.</summary>
    public string Name;
    /// <summary>Province-local map pixel position of the destination.</summary>
    public Vec2i LocalPos;
    /// <summary>Computed route duration, distance, heading, minutes, and destination climate.</summary>
    public TravelRouteResult Route;
}
