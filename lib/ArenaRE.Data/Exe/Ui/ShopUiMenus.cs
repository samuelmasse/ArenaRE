namespace ArenaRE;

/// <summary>Equipment store, Mages Guild, and tavern popup menus unpacked from the executable.</summary>
public readonly record struct ShopUiMenus(
    ShopMenuOptions EquipMain,
    ShopMenuOptions EquipBuy,
    ShopMenuOptions MagesCasterMain,
    ShopMenuOptions MagesNonCasterMain,
    ShopMenuOptions MagesBuyCaster,
    ShopMenuOptions MagesBuyNonCaster,
    ShopMenuOptions MagesBuyPotionsAndMagic,
    ShopMenuOptions TavernMainWithRoom);
