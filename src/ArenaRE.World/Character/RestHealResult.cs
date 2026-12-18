namespace ArenaRE;

/// <summary>Result of applying rest healing for a rest interval.</summary>
/// <param name="HpGained">Actual hit points recovered.</param>
/// <param name="SpGained">Actual spell points recovered (always 0 for non-casters and Sorcerers).</param>
/// <param name="FatigueGained">Actual fatigue points recovered.</param>
/// <param name="IsLowHp">Whether resulting HP remains at or below 10% of MaxHp.</param>
public readonly record struct RestHealResult(
    int HpGained,
    int SpGained,
    int FatigueGained,
    bool IsLowHp);
