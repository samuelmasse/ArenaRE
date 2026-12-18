namespace ArenaRE;

/// <summary>Complete Equipment Store generated inventory catalog.</summary>
/// <param name="Profile">Deterministic rolled shop level, quality, and price factor.</param>
/// <param name="Weapons">Sorted weapon stock entries usable by the player's class.</param>
/// <param name="Armor">Sorted armor and shield stock entries usable by the player's class.</param>
public record StoreStockCatalog(
    ShopProfile Profile,
    List<StoreStockEntry> Weapons,
    List<StoreStockEntry> Armor);
