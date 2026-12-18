namespace ArenaRE;

/// <summary>Groups quest-flow services invoked from city buildings, taverns, temples, and palaces.</summary>
[World]
public class WorldShopQuestBundle(
    WorldBuildingQuestContact contact,
    WorldMainQuestFlow mainQuest,
    WorldArtifactQuestFlow artifacts,
    WorldArtifactInformantFlow informant,
    WorldSideQuestServices sideQuests)
{
    /// <summary>Gets the building main-quest contact checker.</summary>
    public WorldBuildingQuestContact Contact => contact;

    /// <summary>Gets the main-quest progression service.</summary>
    public WorldMainQuestFlow MainQuest => mainQuest;

    /// <summary>Gets the artifact-quest offer and progression service.</summary>
    public WorldArtifactQuestFlow Artifacts => artifacts;

    /// <summary>Gets the tavern artifact-informant negotiation service.</summary>
    public WorldArtifactInformantFlow Informant => informant;

    /// <summary>Gets the bundled radiant palace and tavern errand quest services.</summary>
    public WorldSideQuestServices SideQuests => sideQuests;
}
