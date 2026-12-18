namespace ArenaRE;

/// <summary>Deadline warning or failure event emitted by hourly Palace or daily Errand checks.</summary>
/// <param name="Kind">Event classification.</param>
/// <param name="SlotIndex">Slot index (0..3).</param>
/// <param name="Stage">Quest stage.</param>
/// <param name="TextId">TEMPLATE.DAT message ID to display, if any.</param>
public readonly record struct QuestDeadlineEvent(
    QuestDeadlineEventKind Kind,
    int SlotIndex,
    QuestStage Stage,
    ushort? TextId);
