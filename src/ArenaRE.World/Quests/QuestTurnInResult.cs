namespace ArenaRE;

/// <summary>Result of turning in or advancing a Palace quest or Tavern errand.</summary>
/// <param name="Succeeded">Whether a matching quest was advanced or completed.</param>
/// <param name="IsErrand">Whether the matched record is a Tavern errand.</param>
/// <param name="SlotIndex">Matched slot index (0..3).</param>
/// <param name="Stage">Quest stage.</param>
/// <param name="Reward">Gold and XP reward payload.</param>
/// <param name="CompletionTextId">TEMPLATE.DAT message ID to display.</param>
/// <param name="MidpointReachedOnly">True when Stage 1 reached its midpoint and now directs return to giver.</param>
public readonly record struct QuestTurnInResult(
    bool Succeeded,
    bool IsErrand,
    int SlotIndex,
    QuestStage Stage,
    QuestRewardSummary Reward,
    ushort CompletionTextId,
    bool MidpointReachedOnly);
