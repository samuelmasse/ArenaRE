namespace ArenaRE;

/// <summary>Result of checking experience thresholds against a character class progression curve.</summary>
/// <param name="LeveledUp">Whether the player gained one or more levels.</param>
/// <param name="LevelsGained">Number of levels gained (0 if unchanged).</param>
/// <param name="NewLevel">Updated 0-based character level (display = NewLevel + 1).</param>
/// <param name="NextThreshold">Experience threshold required for the following level.</param>
public readonly record struct LevelUpCheckResult(
    bool LeveledUp,
    int LevelsGained,
    int NewLevel,
    uint NextThreshold);
