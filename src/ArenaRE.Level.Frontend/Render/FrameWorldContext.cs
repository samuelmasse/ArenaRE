namespace ArenaRE;

/// <summary>Per-frame area geometry bounds, outdoor flags, fog color, and active light table.</summary>
public struct FrameWorldContext
{
    /// <summary>Active ceiling height in world units.</summary>
    public int CeilingHeight;
    /// <summary>Whether the active area is outdoors.</summary>
    public bool IsOutdoor;
    /// <summary>Whether the active area is wilderness.</summary>
    public bool IsWilderness;
    /// <summary>Clamped map width in tiles.</summary>
    public int MapWidth;
    /// <summary>Clamped map depth in tiles.</summary>
    public int MapDepth;
    /// <summary>Active fog or dark-band fill palette index.</summary>
    public byte FogFillColor;
    /// <summary>Active shading lookup table for walls, planes, and sprites.</summary>
    public LightTable? LightTable;
}
