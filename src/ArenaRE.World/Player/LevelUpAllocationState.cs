namespace ArenaRE;

/// <summary>Active bonus-point budget and saved vitals snapshot during level-up attribute allocation.</summary>
public struct LevelUpAllocationState
{
    /// <summary>Whether level-up allocation mode is currently active.</summary>
    public bool InLevelUpMode;

    /// <summary>Remaining unspent attribute bonus points.</summary>
    public int BonusPoints;

    /// <summary>Initial bonus points granted at the start of allocation (for undo bounds).</summary>
    public int RolledBonusPoints;

    /// <summary>Saved spell points prior to removing enchanted gear during allocation.</summary>
    public int SavedSpBeforeLevelUp;

    /// <summary>Saved fatigue prior to removing enchanted gear during allocation.</summary>
    public int SavedFatigueBeforeLevelUp;

    /// <summary>Whether Intelligence was edited during this allocation, refilling displayed SP to max.</summary>
    public bool SpRefilledByIntelEdit;
}
