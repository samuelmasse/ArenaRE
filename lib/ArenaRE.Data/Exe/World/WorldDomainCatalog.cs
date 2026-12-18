namespace ArenaRE;

/// <summary>Clock, player, item, shop, text macro, quest, and spellmaker tables unpacked from the executable.</summary>
public readonly record struct WorldDomainCatalog(
    ClockAndPlayerCatalog ClockAndPlayer,
    ShopDomainCatalog Shops,
    TextMacroCatalog TextMacros,
    QuestCatalog Quests,
    SpellmakerCatalog Spellmaker);
