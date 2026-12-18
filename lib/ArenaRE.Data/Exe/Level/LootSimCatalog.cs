namespace ArenaRE;

/// <summary>Loot, corpse drop, Staff sequence, and monster-equipment catalogs unpacked from the Arena executable.</summary>
public readonly record struct LootSimCatalog(
    LootPileTables PileTables,
    LootMessagesCatalog Messages,
    byte[] CorpseLootChancesExtended,
    string[] EndMovies,
    string QuestPersonLinkText,
    MonsterEquipRawTable MonsterEquip,
    string[] StaffPieceLabels);
