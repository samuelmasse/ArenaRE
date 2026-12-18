namespace ArenaRE;

/// <summary>Result of opening a dungeon chest against the active Artifact Quest.</summary>
/// <param name="Outcome">Chest interaction outcome.</param>
/// <param name="TextId">TEMPLATE.DAT message box text ID, if any.</param>
/// <param name="LogTextId">TEMPLATE.DAT logbook text ID, if revealing the Artifact Dungeon.</param>
/// <param name="RevealedProvince">Artifact Dungeon province, if revealed.</param>
/// <param name="RevealedDungeonLocalIndex">Artifact Dungeon local index (2..15), if revealed.</param>
/// <param name="AwardedArtifact">Created legendary artifact item, if awarded.</param>
/// <param name="TriggerFinaleLevelUp">True when Oghma Infinium grants the +50 attribute finale level-up.</param>
/// <param name="NoticeMessage">Optional inventory-full notice message.</param>
public readonly record struct QuestChestResult(
    QuestChestOutcome Outcome,
    ushort? TextId,
    ushort? LogTextId,
    int? RevealedProvince,
    int? RevealedDungeonLocalIndex,
    InventoryItem? AwardedArtifact,
    bool TriggerFinaleLevelUp,
    string? NoticeMessage);
