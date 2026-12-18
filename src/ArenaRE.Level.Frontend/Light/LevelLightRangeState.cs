namespace ArenaRE;

/// <summary>Shade row cutoffs, player light radius, and near-light cache keys owned by <see cref="LevelLightState"/>.</summary>
public struct LevelLightRangeState
{
    public int NearLightCoarseKey;
    public int LightReach;
    public int LightRowLimit;
    public int LightRowDark;
    public int LightRowFar;
    public int PlayerLightRadius;
    public int CustomTorchBonusRadius;
    public bool TablesInitialized;
}
