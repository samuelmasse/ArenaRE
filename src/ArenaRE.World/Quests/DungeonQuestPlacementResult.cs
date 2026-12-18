namespace ArenaRE;

/// <summary>Result of placing dungeon quest flats and artifact chests when entering a dungeon floor.</summary>
/// <param name="PlacedArtifactChest">Whether an artifact Map/Artifact dungeon chest was placed on the final floor.</param>
/// <param name="ArtifactChestSquare">Packed square offset of the placed artifact chest, if placed.</param>
/// <param name="PlacedSideQuestFlats">Whether active Palace quest flats were placed on this floor.</param>
/// <param name="PrimaryFlatSquare">Packed square offset of the primary quest creature or monster flat, if placed.</param>
/// <param name="ExtraFlatSquare">Packed square offset of the Stage 4 secondary NPC or item flat, if placed.</param>
/// <param name="HostageSquare">Packed square offset of the Stage 5 rescued person flat, if placed.</param>
/// <param name="RequiresCrystalTowerAutomapReload">True when entering Crystal Tower.</param>
public readonly record struct DungeonQuestPlacementResult(
    bool PlacedArtifactChest,
    ushort? ArtifactChestSquare,
    bool PlacedSideQuestFlats,
    ushort? PrimaryFlatSquare,
    ushort? ExtraFlatSquare,
    ushort? HostageSquare,
    bool RequiresCrystalTowerAutomapReload);
