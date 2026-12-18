namespace ArenaRE;

/// <summary>Dungeon template, stair offset, and splash-screen assets unpacked from the Arena executable.</summary>
public readonly record struct DungeonAssetCatalog(
    string InfoFileName,
    string MifExtension,
    string RandomMifName,
    string BlankMifName,
    ushort[] StairOffsets,
    byte[] SplashPicIndices,
    string[] SplashPicNames,
    string DungeonTextName);
