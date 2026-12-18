namespace ArenaRE;

/// <summary>Active generated stock catalogs and inventory slot mapping for an open shop session.</summary>
public class ShopStockState
{
    private StoreStockCatalog? storeStock;
    private GuildStockCatalog? guildStock;
    private List<GuildPotionOption> guildPotions = [];
    private List<GuildSpellOption> guildSpells = [];
    private List<TavernRoomOption> tavernRooms = [];
    private List<TavernDrinkOption> tavernDrinks = [];
    private List<TempleAfflictionOption> templeCures = [];
    private readonly List<int> inventorySlotMap = [];

    /// <summary>Gets or sets the active Equipment Store stock catalog.</summary>
    public StoreStockCatalog? StoreStock
    {
        get => storeStock;
        set => storeStock = value;
    }

    /// <summary>Gets or sets the active Mages Guild magic accessory stock catalog.</summary>
    public GuildStockCatalog? GuildStock
    {
        get => guildStock;
        set => guildStock = value;
    }

    /// <summary>Gets or sets the available Mages Guild potion options.</summary>
    public List<GuildPotionOption> GuildPotions
    {
        get => guildPotions;
        set => guildPotions = value;
    }

    /// <summary>Gets or sets the available Mages Guild standard spells.</summary>
    public List<GuildSpellOption> GuildSpells
    {
        get => guildSpells;
        set => guildSpells = value;
    }

    /// <summary>Gets or sets the available Tavern room rental tiers.</summary>
    public List<TavernRoomOption> TavernRooms
    {
        get => tavernRooms;
        set => tavernRooms = value;
    }

    /// <summary>Gets or sets the available Tavern drink menu.</summary>
    public List<TavernDrinkOption> TavernDrinks
    {
        get => tavernDrinks;
        set => tavernDrinks = value;
    }

    /// <summary>Gets or sets the available Temple affliction cures.</summary>
    public List<TempleAfflictionOption> TempleCures
    {
        get => templeCures;
        set => templeCures = value;
    }

    /// <summary>Gets the occupied player inventory slot indices mapped into sell/repair/identify lists.</summary>
    public List<int> InventorySlotMap => inventorySlotMap;

    /// <summary>Clears all generated building catalogs before loading a new building.</summary>
    public void ClearAll()
    {
        storeStock = null;
        guildStock = null;
        guildPotions.Clear();
        guildSpells.Clear();
        tavernRooms.Clear();
        tavernDrinks.Clear();
        templeCures.Clear();
        inventorySlotMap.Clear();
    }

    /// <summary>Refreshes <see cref="InventorySlotMap"/> from the player's occupied inventory slots.</summary>
    public void RefreshOccupiedInventoryMap(WorldSession session)
    {
        inventorySlotMap.Clear();
        var inv = session.Player.Pack.Inventory;

        for (var i = 0; i < inv.Length; i++)
        {
            if (inv[i].IsOccupied)
                inventorySlotMap.Add(i);
        }
    }
}
