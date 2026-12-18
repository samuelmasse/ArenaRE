namespace ArenaRE;

/// <summary>Single generated Mages Guild magic accessory stock entry.</summary>
/// <param name="Item">Finished accessory item record.</param>
/// <param name="AskingPrice">Displayed and haggle-starting price in gold after holiday scaling.</param>
/// <param name="BaseTemplatePrice">Pre-holiday template price used for ascending stock sorting.</param>
/// <param name="MagicKind">Accessory kind (0=Spell Trinket, 1=Attribute Accessory, 2=Armor Accessory).</param>
/// <param name="StockKey">16-bit deduplication key.</param>
public readonly record struct GuildMagicStockEntry(
    InventoryItem Item,
    uint AskingPrice,
    uint BaseTemplatePrice,
    byte MagicKind,
    ushort StockKey);
