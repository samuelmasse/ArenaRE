namespace ArenaRE;

/// <summary>City, wilderness, and dungeon world-generation tables unpacked from the Arena executable.</summary>
public readonly record struct WorldGenCatalog(
    WildWeightedBlockList[] WildBlockLists,
    string[] CityInfNames,
    string[] WildInfNames,
    DungeonAssetCatalog DungeonAssets,
    byte[] InhabitedWildBlockList,
    byte[] CryptSpawnTable);
