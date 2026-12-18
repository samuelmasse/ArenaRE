namespace ArenaRE;

/// <summary>Preallocated starfield table, star cluster pool, and star generation RNG.</summary>
public struct LevelSkyStarData
{
    /// <summary>40-entry celestial star and cluster table.</summary>
    public StarEntry[] StarField;
    /// <summary>250-point procedural star cluster pool.</summary>
    public StarClusterPoint[] StarClusters;
    /// <summary>Deterministic RNG used to build the area starfield.</summary>
    public ArenaRng StarRng;
}
