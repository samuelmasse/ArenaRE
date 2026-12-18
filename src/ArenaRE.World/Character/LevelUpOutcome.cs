namespace ArenaRE;

/// <summary>Outcome of executing character level-up progression.</summary>
/// <param name="LeveledUp">Whether one or more levels were gained.</param>
/// <param name="Disabled">Whether level-up processing was blocked by game flags.</param>
/// <param name="LevelsGained">Number of levels gained.</param>
/// <param name="NewLevel">Updated 0-based level.</param>
/// <param name="TotalHpGained">Sum of per-level hit-die plus HpMod gains added to maximum HP.</param>
/// <param name="RolledBonusPoints">Bonus attribute points rolled when requested (or 0 when deferred).</param>
public readonly record struct LevelUpOutcome(
    bool LeveledUp,
    bool Disabled,
    int LevelsGained,
    int NewLevel,
    int TotalHpGained,
    int RolledBonusPoints);
