namespace ArenaRE;

/// <summary>One offset pixel belonging to a procedural star cluster.</summary>
public struct StarClusterPoint
{
    /// <summary>Signed horizontal pixel offset encoded as unsigned.</summary>
    public ushort DeltaX;
    /// <summary>Signed vertical pixel offset encoded as unsigned.</summary>
    public ushort DeltaY;
    /// <summary>Star palette color index.</summary>
    public ushort Color;
}
