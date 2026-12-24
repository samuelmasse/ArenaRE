namespace ArenaRE;

/// <summary>Active stacked menu page within a building service screen.</summary>
public enum ShopMenuPage
{
    /// <summary>Building root service menu.</summary>
    Root = 0,

    /// <summary>Equipment Store Buy submenu (Weapons / Armor).</summary>
    StoreBuy = 1,

    /// <summary>Equipment Store Repair submenu (Repair an Item / Claim Repairs).</summary>
    StoreRepair = 2,

    /// <summary>Mages Guild Buy submenu (Potions / Spells / Magic Items).</summary>
    GuildBuy = 3,

    /// <summary>Mages Guild Steal submenu (Potions / Magic Items).</summary>
    GuildSteal = 4,

    /// <summary>Tavern Rumor Type submenu (General / Work).</summary>
    TavernRumorType = 5,
}
