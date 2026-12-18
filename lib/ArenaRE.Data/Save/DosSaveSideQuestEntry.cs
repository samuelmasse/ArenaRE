namespace ArenaRE;

/// <summary>One decoded palace quest or tavern errand record stored inside a DOS game-state block.</summary>
public readonly record struct DosSaveSideQuestEntry(
    bool IsErrand,
    int LocalSlot,
    uint Seed,
    ushort Flags,
    uint StartMinutes,
    uint DeadlineMinutes,
    uint RewardGold,
    Vec2i TargetLocationAndProvince);
