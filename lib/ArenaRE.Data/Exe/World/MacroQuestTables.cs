namespace ArenaRE;

/// <summary>Quest task, relation, errand item, artifact, and main-quest names unpacked from the executable.</summary>
public readonly record struct MacroQuestTables(
    string[] QuestTaskNames,
    string[] QuestRelationNames,
    string[] QuestMessageItems,
    string[] QuestErrandItems,
    string[] ArtifactQuestNames,
    byte[] MainQuestProvinces,
    string[] MainQuestContactCities,
    string[] MainQuestDungeons);
