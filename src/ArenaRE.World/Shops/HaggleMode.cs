namespace ArenaRE;

/// <summary>Active shop or informant negotiation mode.</summary>
public enum HaggleMode : byte
{
    /// <summary>Equipment Store purchase negotiation.</summary>
    Buy = 1,

    /// <summary>Mages Guild purchase negotiation for potions, spells, and magic items.</summary>
    BuyGuild = 2,

    /// <summary>Tavern room rental negotiation.</summary>
    TavernRoom = 3,

    /// <summary>Equipment Store item sale negotiation.</summary>
    Sell = 4,

    /// <summary>Artifact or quest informant primary price negotiation.</summary>
    Informant = 5,

    /// <summary>Artifact or quest informant repeat price negotiation.</summary>
    InformantSecondary = 6,

    /// <summary>Equipment Store repair gold and turnaround days negotiation.</summary>
    Repair = 7,

    /// <summary>Mages Guild Detect Magic identify fee confirmation.</summary>
    Identify = 8,
}
