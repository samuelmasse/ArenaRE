namespace ArenaRE;

/// <summary>City building record lists (4-byte packed building descriptors) used by quest and errand goal generators.</summary>
/// <param name="Taverns">Four-byte tavern records.</param>
/// <param name="Temples">Four-byte temple records.</param>
/// <param name="Stores">Four-byte equipment store records.</param>
/// <param name="PalaceSquare">Palace doorway packed square word.</param>
/// <param name="SpecialSquare">Special building square word.</param>
public readonly record struct CityBuildingDirectory(
    IReadOnlyList<uint> Taverns,
    IReadOnlyList<uint> Temples,
    IReadOnlyList<uint> Stores,
    ushort PalaceSquare,
    ushort SpecialSquare);
