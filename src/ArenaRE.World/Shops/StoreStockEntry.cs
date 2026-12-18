namespace ArenaRE;

/// <summary>Single Equipment Store weapon or armor stock item.</summary>
/// <param name="Item">Finished inventory item record ready for insertion.</param>
/// <param name="AskingPrice">Displayed and haggle-starting price in gold after holiday scaling.</param>
/// <param name="BaseTemplatePrice">Pre-holiday template price used for ascending stock sorting.</param>
/// <param name="IsWeapon">Whether this entry belongs to the weapon list rather than armor.</param>
/// <param name="IsMagic">Whether this item has material or enchantment magic bonuses.</param>
/// <param name="ArmorKind">Armor kind byte for plain armor (0=Plate, 1=Chain, 2=Leather).</param>
public readonly record struct StoreStockEntry(
    InventoryItem Item,
    uint AskingPrice,
    uint BaseTemplatePrice,
    bool IsWeapon,
    bool IsMagic,
    byte ArmorKind);
