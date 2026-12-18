namespace ArenaRE;

/// <summary>Fatal or unconscious outcome triggered when fatigue falls below zero.</summary>
public enum ExhaustionOutcome
{
    /// <summary>Fatigue remained non-negative; no exhaustion event occurred.</summary>
    None = 0,
    /// <summary>Collapsed unconscious out of combat and water (heals 1 hour and advances 60 minutes).</summary>
    Collapsed = 1,
    /// <summary>Collapsed with hostile enemies nearby (fatal exhaustion in combat).</summary>
    DiedInCombat = 2,
    /// <summary>Collapsed while swimming in unsafe water (fatal drowning exhaustion).</summary>
    Drowned = 3,
}
