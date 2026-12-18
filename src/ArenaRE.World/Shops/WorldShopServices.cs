namespace ArenaRE;

/// <summary>Playthrough-scoped facade aggregating all building shop, guild, tavern, and temple services.</summary>
[World]
public class WorldShopServices(
    WorldShopPricing pricing,
    WorldShopRolls rolls,
    WorldStoreStock storeStock,
    WorldStoreServices store,
    WorldGuildStock guildStock,
    WorldGuildServices guild,
    WorldTavernServices tavern,
    WorldTempleServices temple)
{
    /// <summary>Gets holiday pricing and identify fee calculations.</summary>
    public WorldShopPricing Pricing => pricing;

    /// <summary>Gets shop tier, quality, lockpick, and potion roll services.</summary>
    public WorldShopRolls Rolls => rolls;

    /// <summary>Gets Equipment Store stock generation.</summary>
    public WorldStoreStock StoreStock => storeStock;

    /// <summary>Gets Equipment Store buying, selling, repair, and stealing services.</summary>
    public WorldStoreServices Store => store;

    /// <summary>Gets Mages Guild potion, spell, and magic accessory stock generation.</summary>
    public WorldGuildStock GuildStock => guildStock;

    /// <summary>Gets Mages Guild purchasing, identification, and stealing services.</summary>
    public WorldGuildServices Guild => guild;

    /// <summary>Gets Tavern room, sneaking, and drink services.</summary>
    public WorldTavernServices Tavern => tavern;

    /// <summary>Gets Temple healing, curing, blessing, and building quest contact services.</summary>
    public WorldTempleServices Temple => temple;
}
