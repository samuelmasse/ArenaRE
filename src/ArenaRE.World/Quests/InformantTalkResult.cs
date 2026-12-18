namespace ArenaRE;

/// <summary>Result of initiating or resolving an Artifact Quest tavern informant conversation.</summary>
/// <param name="Outcome">Informant interaction outcome.</param>
/// <param name="Price">Current informant gold price.</param>
/// <param name="DaysLeft">Signed remaining informant days.</param>
/// <param name="Haggle">Haggle parameters when <paramref name="Outcome"/> is <see cref="InformantTalkOutcome.NeedHaggle"/>.</param>
/// <param name="LogTextId">TEMPLATE.DAT logbook text ID when a Map Dungeon is revealed.</param>
/// <param name="Reveal">Revealed Map Dungeon metadata, if revealed.</param>
/// <param name="NoticeMessage">Optional notice message (e.g., insufficient gold).</param>
/// <param name="FollowUpDialogRow">Optional follow-up artfact2 dialog row after a paid choice.</param>
public readonly record struct InformantTalkResult(
    InformantTalkOutcome Outcome,
    ushort Price,
    short DaysLeft,
    InformantHaggleParams Haggle,
    ushort? LogTextId,
    QuestDungeonUnlock Reveal,
    string? NoticeMessage,
    byte? FollowUpDialogRow);
