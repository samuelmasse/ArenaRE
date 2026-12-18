namespace ArenaRE;

/// <summary>Map placement and serialization metadata for a floor loot container.</summary>
public struct LootPileLocation
{
    /// <summary>Map tile coordinate containing this pile.</summary>
    public Vec2i Tile;

    /// <summary>Zero-based dungeon floor level of this pile.</summary>
    public byte FloorLevel;

    /// <summary>Location place category controlling pile treasure curves.</summary>
    public PilePlaceKind PlaceKind;

    /// <summary>Optional pile suffix name index (0xFF when unused).</summary>
    public byte NameIndex;

    /// <summary>Original map item flat ID (1..8) for lazy map-placed loot generation.</summary>
    public int MapItemId;
}
