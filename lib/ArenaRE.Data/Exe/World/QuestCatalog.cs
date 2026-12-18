namespace ArenaRE;

/// <summary>All main-quest, sidequest, and artifact tables unpacked from the Arena executable.</summary>
public readonly record struct QuestCatalog(
    QuestRollTables Rolls,
    QuestMiscTables Misc,
    QuestMainTables Main,
    QuestAssetsAndMessages Assets);
