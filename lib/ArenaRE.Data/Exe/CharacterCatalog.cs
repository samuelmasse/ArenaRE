namespace ArenaRE;

/// <summary>Static playable class and race definitions extracted from ACD.EXE.</summary>
public readonly record struct CharacterCatalog(
    IReadOnlyList<ClassDef> Classes,
    IReadOnlyList<int> AlphabeticalClassIndices,
    IReadOnlyList<RaceDef> Races,
    IReadOnlyList<Box2i> StatAllocationRegions,
    IReadOnlyList<Box2i> PortraitRegions);
