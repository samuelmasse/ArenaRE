namespace ArenaRE;

/// <summary>Placed distant mountain and cloud tables plus placement RNG.</summary>
public struct LevelSkyHorizonState
{
    /// <summary>Placed horizon mountain silhouette entries.</summary>
    public SkyObjectEntry[] SkyMountains;
    /// <summary>Placed sky cloud sprite entries.</summary>
    public SkyObjectEntry[] SkyClouds;
    /// <summary>Active count of placed horizon mountains.</summary>
    public int MountainCount;
    /// <summary>Active count of placed sky clouds.</summary>
    public int CloudCount;
    /// <summary>Deterministic RNG used for placing horizon objects.</summary>
    public ArenaRng PlacementRng;
}
