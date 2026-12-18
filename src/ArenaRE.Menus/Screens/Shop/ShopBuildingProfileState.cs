namespace ArenaRE;

/// <summary>Mutable building display title, merchant identity, profile, and quest-contact flag.</summary>
public struct ShopBuildingProfileState
{
    /// <summary>Banner title of the building.</summary>
    public string BuildingTitle;

    /// <summary>Generated display name of the merchant, innkeeper, or guildmaster.</summary>
    public string MerchantName;

    /// <summary>Rolled shop level, quality, and price factor profile.</summary>
    public ShopProfile ShopProfile;

    /// <summary>Whether a Staff of Chaos main-quest contact resides in this building.</summary>
    public bool IsMainQuestContactHere;
}
