namespace ArenaRE;

/// <summary>Simulation and draw coordinates for one drifting snowflake particle.</summary>
public struct SnowFlakeState
{
    /// <summary>Next simulation X position.</summary>
    public ushort X;
    /// <summary>Next simulation Y position.</summary>
    public ushort Y;
    /// <summary>Current render X position.</summary>
    public ushort DrawX;
    /// <summary>Current render Y position.</summary>
    public ushort DrawY;
    /// <summary>Signed horizontal drift velocity (+2 or -2 encoded as unsigned).</summary>
    public ushort Drift;
    /// <summary>Whether the flake draws as a 2x2 block rather than a single pixel.</summary>
    public bool IsLarge;
    /// <summary>Whether this snowflake has a valid visible draw position.</summary>
    public bool HasDrawPosition;
}
