namespace ArenaRE;

/// <summary>Simulation and draw coordinates for one wind-slanted raindrop streak.</summary>
public struct RainDropState
{
    /// <summary>Next simulation X position.</summary>
    public ushort X;
    /// <summary>Next simulation Y position.</summary>
    public ushort Y;
    /// <summary>Current render X position.</summary>
    public ushort DrawX;
    /// <summary>Current render Y position.</summary>
    public ushort DrawY;
    /// <summary>Whether this raindrop has a valid visible draw position.</summary>
    public bool HasDrawPosition;
}
