namespace ArenaRE;

/// <summary>Gold and XP payout terms for a completed Palace quest or Tavern errand.</summary>
/// <param name="RewardGold">Primary gold awarded (0 on Stage 1 midpoint advance).</param>
/// <param name="BonusGold">Bonus gold word on the quest record.</param>
/// <param name="XpPerLevel">XP multiplier per player level (500 Palace, 50 Errand, 0 midpoint).</param>
public readonly record struct QuestRewardSummary(
    uint RewardGold,
    ushort BonusGold,
    ushort XpPerLevel);
