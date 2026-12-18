namespace ArenaRE;

/// <summary>Result of awarding experience points to the player.</summary>
/// <param name="PreviousXp">Total experience points before the award.</param>
/// <param name="NewXp">Total experience points after wrapping 32-bit addition.</param>
/// <param name="NextLevelThreshold">Total experience points required for the next level.</param>
/// <param name="ReadyToLevelUp">Whether <paramref name="NewXp"/> meets or exceeds <paramref name="NextLevelThreshold"/>.</param>
public readonly record struct XpAwardResult(
    uint PreviousXp,
    uint NewXp,
    uint NextLevelThreshold,
    bool ReadyToLevelUp);
