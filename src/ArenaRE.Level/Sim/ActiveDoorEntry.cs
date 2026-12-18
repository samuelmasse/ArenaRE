namespace ArenaRE;

/// <summary>Mutable animation entry for a single opening or closing voxel door.</summary>
public struct ActiveDoorEntry(Vec2i tile, int holdTicks, bool closing)
{
    private Vec2i tile = tile;
    private int holdTicks = holdTicks;
    private bool closing = closing;

    /// <summary>Gets or sets the door tile coordinate.</summary>
    public Vec2i Tile
    {
        get => tile;
        set => tile = value;
    }

    /// <summary>Gets or sets remaining open hold ticks.</summary>
    public int HoldTicks
    {
        get => holdTicks;
        set => holdTicks = value;
    }

    /// <summary>Gets or sets whether the door is currently closing.</summary>
    public bool Closing
    {
        get => closing;
        set => closing = value;
    }
}
