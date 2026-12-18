namespace ArenaRE;

/// <summary>Active radiant sidequest summary record across Palace quest and Tavern errand slots.</summary>
/// <param name="SlotIndex">Slot index (0..3 for Palace quests, 4..7 for Tavern errands).</param>
/// <param name="GiverName">Display name of the quest giver or origin settlement.</param>
/// <param name="ObjectiveSummary">Human-readable objective summary.</param>
/// <param name="TargetProvince">Target Tamriel province index (0..8).</param>
/// <param name="TargetLocationId">Packed target location ID byte.</param>
/// <param name="RewardGold">Primary gold reward.</param>
/// <param name="RemainingHours">Remaining time in Tamriel hours.</param>
/// <param name="IsCompleted">Whether the quest objective has been reached.</param>
public readonly record struct SideQuestEntry(
    int SlotIndex,
    string GiverName,
    string ObjectiveSummary,
    int TargetProvince,
    int TargetLocationId,
    int RewardGold,
    int RemainingHours,
    bool IsCompleted);
