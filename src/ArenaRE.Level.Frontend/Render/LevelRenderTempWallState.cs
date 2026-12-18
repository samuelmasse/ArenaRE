namespace ArenaRE;

/// <summary>Active temporary Passwall/Create Wall dissolve slots and deferred completed effect flat removals.</summary>
public struct LevelRenderTempWallState
{
    /// <summary>Preallocated temporary wall dissolve slots.</summary>
    public TempWallEntry[] TempWalls;
    /// <summary>Active count of running temporary wall dissolve animations.</summary>
    public int ActiveTempWallCount;
    /// <summary>Completed one-shot effect flat Ents queued for disposal at frame end.</summary>
    public EntMutIdx[] PendingEffectRemovals;
    /// <summary>Active count of queued effect flat removals.</summary>
    public int PendingEffectRemovalCount;
}
