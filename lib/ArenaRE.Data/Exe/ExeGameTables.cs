namespace ArenaRE;

/// <summary>All static runtime gameplay tables unpacked from ACD.EXE.</summary>
public readonly record struct ExeGameTables(
    CombatTables Combat,
    MagicTables Magic,
    ItemTables Items,
    WorldTables World,
    EncounterTables Encounters,
    TextTables Text,
    ShopTables Shops,
    ExeDomainCatalogs Domains);
