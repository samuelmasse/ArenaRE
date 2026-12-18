namespace ArenaRE;

/// <summary>Grouped UI screen catalogs unpacked from the Arena executable.</summary>
public readonly record struct UiScreenCatalog(
    AutomapCatalog Automap,
    CharCreationCatalog CharCreation,
    CharSheetCatalog CharSheet,
    PlayUiCatalog PlayUi,
    NpcTalkCatalog NpcTalk,
    ShopUiCatalog ShopUi,
    TravelMapCatalog TravelMap);
