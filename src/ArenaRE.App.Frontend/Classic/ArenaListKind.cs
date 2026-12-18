namespace ArenaRE;

/// <summary>Classic scrollable list popup panel kinds (0..11).</summary>
public enum ArenaListKind
{
    /// <summary>Generic POPUP list.</summary>
    Generic = 0,

    /// <summary>Weapon store inventory popup.</summary>
    StoreWeapons = 1,

    /// <summary>Armor store inventory popup.</summary>
    StoreArmor = 2,

    /// <summary>Spellmaker effect list popup.</summary>
    Spellmaker = 3,

    /// <summary>Miscellaneous popup list.</summary>
    MiscPopup = 4,

    /// <summary>Alternate load/save slot list.</summary>
    LoadSaveAlt = 5,

    /// <summary>Character creation class selection popup.</summary>
    CharClass = 6,

    /// <summary>Mages Guild magic item/spell popup.</summary>
    GuildMagic = 7,

    /// <summary>Travel map search results popup.</summary>
    TravelSearch = 8,

    /// <summary>NPC Where Is location list popup.</summary>
    NpcWhereIs = 9,

    /// <summary>Titled NEWPOP list popup.</summary>
    TitledPopup = 10,

    /// <summary>Untitled NEWPOP list popup.</summary>
    NewPopList = 11,
}
