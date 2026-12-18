namespace ArenaRE;

/// <summary>Grouped level simulation catalogs unpacked from the Arena executable.</summary>
public readonly record struct LevelSimCatalog(
    WorldGenCatalog WorldGen,
    CombatAndAiCatalog CombatAndAi,
    RestAndVisionCatalog RestAndVision,
    DoorAndLockCatalog Doors,
    LootSimCatalog Loot);
