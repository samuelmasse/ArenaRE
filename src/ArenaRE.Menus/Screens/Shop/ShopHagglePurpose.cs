namespace ArenaRE;

/// <summary>Transaction target currently being negotiated through <see cref="WorldHaggle"/>.</summary>
public enum ShopHagglePurpose
{
    /// <summary>No haggle active.</summary>
    None = 0,

    /// <summary>Buying a weapon from an Equipment Store.</summary>
    StoreBuyWeapon = 1,

    /// <summary>Buying armor from an Equipment Store.</summary>
    StoreBuyArmor = 2,

    /// <summary>Selling an inventory item to an Equipment Store.</summary>
    StoreSell = 3,

    /// <summary>Negotiating price and duration for an Equipment Store repair.</summary>
    StoreRepair = 4,

    /// <summary>Buying a batch of potions from a Mages Guild.</summary>
    GuildBuyPotion = 5,

    /// <summary>Buying a standard spell from a Mages Guild.</summary>
    GuildBuySpell = 6,

    /// <summary>Buying a magic accessory from a Mages Guild.</summary>
    GuildBuyMagicItem = 7,

    /// <summary>Paying a Mages Guild identification fee.</summary>
    GuildIdentify = 8,

    /// <summary>Renting a tavern room for one or more nights.</summary>
    TavernRoom = 9,

    /// <summary>Negotiating gold for an artifact informant map location.</summary>
    TavernInformant = 10,
}
