namespace ArenaRE;

/// <summary>Complete Mages Guild generated magic accessory catalog.</summary>
/// <param name="Profile">Deterministic rolled guild level, quality, and price factor.</param>
/// <param name="Items">Sorted magic accessories generated for this guild.</param>
public record GuildStockCatalog(
    ShopProfile Profile,
    List<GuildMagicStockEntry> Items);
