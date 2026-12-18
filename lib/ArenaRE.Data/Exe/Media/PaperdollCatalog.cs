namespace ArenaRE;

/// <summary>Paperdoll material palette bases, armor-class label coordinates, and helmet tints.</summary>
public readonly record struct PaperdollCatalog(
    byte[] MaterialColorBases,
    Vec2i[] ArmorClassPositionsMale,
    Vec2i[] ArmorClassPositionsFemale,
    byte[] HelmetTintIndices,
    byte[]?[] HelmetTintTablesByRace);
