namespace ArenaRE;

/// <summary>Active temporary Passwall or Create Wall 16-frame dissolve animation slot.</summary>
public struct TempWallEntry
{
    /// <summary>Whether this animation slot is currently active.</summary>
    public bool Active;
    /// <summary>Linear 128x128 grid cell index.</summary>
    public int CellIndex;
    /// <summary>True for Create Wall fade-in; false for Passwall dissolve.</summary>
    public bool IsCreateWall;
    /// <summary>Remaining PIT ticks before the transition finishes.</summary>
    public int RemainingTicks;
    /// <summary>Current shading fade step (0..13).</summary>
    public int ShadeStep;
    /// <summary>Original wall tile word captured when the dissolve started.</summary>
    public ushort SavedWallWord;
}
