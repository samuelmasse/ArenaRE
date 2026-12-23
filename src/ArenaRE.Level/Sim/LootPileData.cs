namespace ArenaRE;

/// <summary>Interactive loot container held on the dungeon floor or a fallen actor corpse.</summary>
public class LootPileData
{
    private readonly string title;
    private readonly List<InventoryItem> items;
    private int goldAmount;
    private byte heldKeyId;
    private LootPileFlags flags;
    private LootPileLocation location;
    private string corpseName;

    /// <summary>Gets the display header for this loot pile.</summary>
    public string Title => title;

    /// <summary>Gets the list of items remaining in this pile.</summary>
    public List<InventoryItem> Items => items;

    /// <summary>Gets whether this pile has no remaining gold, key, or items.</summary>
    public bool IsEmpty => !IsUnrolledMapPile && goldAmount <= 0 && heldKeyId == 0 && items.Count == 0;

    /// <summary>Gets or sets remaining gold pieces in this pile.</summary>
    public int Gold
    {
        get => goldAmount;
        set => goldAmount = Math.Max(0, value);
    }

    /// <summary>Gets or sets the 1-based dungeon key ID carried by this pickup (0 if none).</summary>
    public byte KeyId
    {
        get => heldKeyId;
        set => heldKeyId = value;
    }

    /// <summary>Gets or sets whether this map-placed pile has not yet rolled its contents on first click.</summary>
    public bool IsUnrolledMapPile
    {
        get => (flags & LootPileFlags.UnrolledMapPile) != 0;
        set => SetFlag(LootPileFlags.UnrolledMapPile, value);
    }

    /// <summary>Gets or sets the original map item flat ID (1..8) for lazy map-placed loot generation.</summary>
    public int MapItemId
    {
        get => location.MapItemId;
        set => location.MapItemId = value;
    }

    /// <summary>Gets or sets the 2D map tile coordinate of this pile.</summary>
    public Vec2i Tile
    {
        get => location.Tile;
        set => location.Tile = value;
    }

    /// <summary>Gets or sets the 0-based dungeon floor level of this pile.</summary>
    public byte FloorLevel
    {
        get => location.FloorLevel;
        set => location.FloorLevel = value;
    }

    /// <summary>Gets or sets the location place category of this pile.</summary>
    public PilePlaceKind PlaceKind
    {
        get => location.PlaceKind;
        set => location.PlaceKind = value;
    }

    /// <summary>Gets or sets the optional pile name index (0xFF when unused).</summary>
    public byte NameIndex
    {
        get => location.NameIndex;
        set => location.NameIndex = value;
    }

    /// <summary>Gets or sets whether this pile contains player-dropped items.</summary>
    public bool IsPlayerDropped
    {
        get => (flags & LootPileFlags.PlayerDropped) != 0;
        set => SetFlag(LootPileFlags.PlayerDropped, value);
    }

    /// <summary>Gets or sets whether this container represents a fallen creature or NPC corpse.</summary>
    public bool IsCorpse
    {
        get => (flags & LootPileFlags.Corpse) != 0;
        set => SetFlag(LootPileFlags.Corpse, value);
    }

    /// <summary>Gets or sets whether this container is a locked chest requiring Open magic or lockpicking.</summary>
    public bool IsLockedChest
    {
        get => (flags & LootPileFlags.LockedChest) != 0;
        set => SetFlag(LootPileFlags.LockedChest, value);
    }

    /// <summary>Gets or sets whether this map-placed container originated from the floor plane.</summary>
    public bool IsFloorPlaneFlat
    {
        get => (flags & LootPileFlags.FloorPlaneFlat) != 0;
        set => SetFlag(LootPileFlags.FloorPlaneFlat, value);
    }

    /// <summary>Gets or sets whether this dropped pile still needs its wall-plane flat written on sheet close.</summary>
    public bool NeedsWallFlatPlacement
    {
        get => (flags & LootPileFlags.NeedsWallFlatPlacement) != 0;
        set => SetFlag(LootPileFlags.NeedsWallFlatPlacement, value);
    }

    /// <summary>Gets or sets the monster or NPC class display name for corpse empty messages.</summary>
    public string CorpseName
    {
        get => corpseName;
        set => corpseName = value;
    }

    /// <summary>Creates a new loot container with the specified display header, gold, key, and items.</summary>
    public LootPileData(string title, int gold, byte keyId, List<InventoryItem> items)
    {
        this.title = title;
        this.items = items;
        goldAmount = Math.Max(0, gold);
        heldKeyId = keyId;
        location = new()
        {
            PlaceKind = PilePlaceKind.Outdoors,
            NameIndex = DosFloorPileRecord.NoNameSentinel,
        };
        corpseName = string.Empty;
    }

    private void SetFlag(LootPileFlags flag, bool value)
    {
        if (value)
            flags |= flag;
        else
            flags &= ~flag;
    }
}
