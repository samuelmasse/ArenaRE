namespace ArenaRE;

/// <summary>Outcome of opening a dungeon chest against the active Artifact Quest.</summary>
public enum QuestChestOutcome
{
    /// <summary>Not in a dungeon or chest square does not match active target.</summary>
    NotQuestChest,

    /// <summary>Map Dungeon chest opened: Artifact Dungeon revealed.</summary>
    RevealedArtifactDungeon,

    /// <summary>Artifact Dungeon chest opened: legendary artifact added to inventory.</summary>
    AwardedArtifact,

    /// <summary>Artifact Dungeon chest held Oghma Infinium: trigger +50 attribute finale level-up.</summary>
    TriggeredOghmaFinale,

    /// <summary>Artifact Dungeon chest reached but player inventory has no free slot.</summary>
    InventoryFull,
}
