namespace ArenaRE;

/// <summary>Main-quest and artifact-quest location and template tables unpacked from the executable.</summary>
public readonly record struct QuestMainTables(
    byte[] ArtifactQuestProvinces,
    byte[] ArtifactQuestPieces,
    byte[] MainQuestProvinces,
    byte[] MainQuestBuildings,
    string[] MainQuestTowns,
    string[] MainQuestTemples,
    string[] PersonDungeonTemplates);
