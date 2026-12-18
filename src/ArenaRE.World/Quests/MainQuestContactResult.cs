namespace ArenaRE;

/// <summary>Result of interacting with a Main Quest contact NPC or asking townsfolk for Main Quest hints.</summary>
/// <param name="Outcome">Resolved contact or hint outcome.</param>
/// <param name="TextId">TEMPLATE.DAT text ID to display, if any.</param>
/// <param name="LogTextId">TEMPLATE.DAT logbook text ID to record, if any.</param>
/// <param name="DungeonUnlock">Clue or Staff dungeon unlock metadata, if unlocked.</param>
/// <param name="AlreadyMetMessage">Notice message when returning <see cref="MainQuestContactOutcome.AlreadyMetNotice"/>.</param>
/// <param name="RequiresYesNo">Whether <paramref name="TextId"/> must be displayed as a Yes/No prompt.</param>
/// <param name="Stage">Active Main Quest stage (0..7).</param>
public readonly record struct MainQuestContactResult(
    MainQuestContactOutcome Outcome,
    ushort? TextId,
    ushort? LogTextId,
    QuestDungeonUnlock DungeonUnlock,
    string? AlreadyMetMessage,
    bool RequiresYesNo,
    int Stage);
