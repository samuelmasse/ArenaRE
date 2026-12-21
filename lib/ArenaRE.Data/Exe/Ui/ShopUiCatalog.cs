namespace ArenaRE;

/// <summary>All shop, guild, tavern, and temple UI menus and messages unpacked from the executable.</summary>
public readonly record struct ShopUiCatalog(
    ShopUiMenus Menus,
    ShopUiMessages Messages,
    ShopUiTempleMessages Temple,
    string[] QuestOfferOptions);
