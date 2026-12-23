namespace ArenaRE;

/// <summary>Active scrollable list purpose inside a building service screen.</summary>
public enum ShopListPurpose
{
    /// <summary>No list open.</summary>
    None = 0,

    /// <summary>Equipment Store weapon purchase list.</summary>
    StoreBuyWeapons = 1,

    /// <summary>Equipment Store armor purchase list.</summary>
    StoreBuyArmor = 2,

    /// <summary>Player inventory list for selling at an Equipment Store.</summary>
    StoreSellInventory = 3,

    /// <summary>Player inventory list for submitting Equipment Store repairs.</summary>
    StoreRepairInventory = 4,

    /// <summary>Mages Guild potion catalog.</summary>
    GuildBuyPotions = 5,

    /// <summary>Mages Guild standard spell catalog.</summary>
    GuildBuySpells = 6,

    /// <summary>Mages Guild magic accessory catalog.</summary>
    GuildBuyMagicItems = 7,

    /// <summary>Player inventory list for Mages Guild identification.</summary>
    GuildIdentifyInventory = 8,

    /// <summary>Tavern room rental tiers.</summary>
    TavernRentRoom = 9,

    /// <summary>Tavern drinks catalog.</summary>
    TavernBuyDrink = 10,

    /// <summary>Temple curable afflictions list.</summary>
    TempleCures = 11,

    /// <summary>Equipment Store pending repair jobs list for inspection or pickup.</summary>
    StoreRepairJobs = 12,

    /// <summary>Equipment Store repair quote refusal reasons list.</summary>
    StoreRepairReasons = 13,
}
