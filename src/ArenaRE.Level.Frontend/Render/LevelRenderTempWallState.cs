namespace ArenaRE;

/// <summary>Active temporary Passwall/Create Wall dissolve slots and deferred completed effect flat removals.</summary>
public struct LevelRenderTempWallState
{
    /// <summary>Preallocated temporary wall dissolve slots.</summary>
    public TempWallEntry[] TempWalls;
    /// <summary>Active count of running temporary wall dissolve animations.</summary>
    public int ActiveTempWallCount;
    /// <summary>Whether a drawn temporary wall has already stepped its fade progress during the current frame.</summary>
    public bool SteppedThisFrame;
    /// <summary>Completed one-shot effect flat Ents queued for disposal at frame end.</summary>
    public EntMutIdx[] PendingEffectRemovals;
    /// <summary>Active count of queued effect flat removals.</summary>
    public int PendingEffectRemovalCount;
    /// <summary>Whether a dissolving temporary wall latched a pending flat shade override for the next unclipped face.</summary>
    public bool HasPendingTempWallShade;
    /// <summary>Pending flat shade row latched by the most recently visited dissolving temporary wall side.</summary>
    public int PendingTempWallShade;
    /// <summary>Non-temp wall faces that consumed a leaked pending temp-wall flat shade override on the current frame.</summary>
    public List<TempWallShadeLeak> LeakedShades;
}
