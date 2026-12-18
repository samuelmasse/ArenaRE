namespace ArenaRE;

/// <summary>Outcome of bashing a closed city or wilderness building doorway.</summary>
public enum CombatBashWallOutcome
{
    /// <summary>Target building was currently open for business.</summary>
    BuildingOpen = 0,
    /// <summary>Break-in attempt was witnessed and city guards were alerted.</summary>
    CaughtByGuards = 1,
    /// <summary>Strength bash check failed against the locked doorway.</summary>
    StrengthCheckFailed = 2,
    /// <summary>Break-in succeeded and dispatched the doorway trigger.</summary>
    BrokeIn = 3,
}
