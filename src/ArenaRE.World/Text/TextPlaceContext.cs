namespace ArenaRE;

/// <summary>Building name overrides, compass target/player coordinates, and place source mode for text expansion.</summary>
public class TextPlaceContext
{
    private string? tavernName;
    private string? templeName;
    private string? storeName;
    private string? directionText;
    private string? objectName;
    private Vec2i targetPlace;
    private Vec2i playerTile;
    private byte placeSourceMode = 1;

    /// <summary>Gets a reference to an explicit tavern name override.</summary>
    public ref string? TavernName => ref tavernName;
    /// <summary>Gets a reference to an explicit temple name override.</summary>
    public ref string? TempleName => ref templeName;
    /// <summary>Gets a reference to an explicit equipment store name override.</summary>
    public ref string? StoreName => ref storeName;
    /// <summary>Gets a reference to an explicit 8-way compass direction override.</summary>
    public ref string? DirectionText => ref directionText;
    /// <summary>Gets a reference to an explicit quest organization or object override.</summary>
    public ref string? ObjectName => ref objectName;
    /// <summary>Gets a reference to the target place coordinates updated by city, store, and quest-location macros.</summary>
    public ref Vec2i TargetPlace => ref targetPlace;
    /// <summary>Gets a reference to the player's current map tile coordinates.</summary>
    public ref Vec2i PlayerTile => ref playerTile;
    /// <summary>Gets a reference to the tavern/place source mode (0=default words, 0xFF=fallback quest, else active area).</summary>
    public ref byte PlaceSourceMode => ref placeSourceMode;

    /// <summary>Clears transient building and direction overrides for a new conversation.</summary>
    public void ResetForDialogue()
    {
        tavernName = null;
        templeName = null;
        storeName = null;
        directionText = null;
        objectName = null;
    }
}
