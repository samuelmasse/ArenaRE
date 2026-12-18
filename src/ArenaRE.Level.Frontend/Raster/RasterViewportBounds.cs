namespace ArenaRE;

/// <summary>Active inclusive viewport clip rectangle, horizon scanline, and near culling threshold.</summary>
public struct RasterViewportBounds
{
    /// <summary>Inclusive left clip X boundary.</summary>
    public int ClipLeft;
    /// <summary>Inclusive top clip Y boundary.</summary>
    public int ClipTop;
    /// <summary>Inclusive right clip X boundary.</summary>
    public int ClipRight;
    /// <summary>Inclusive bottom clip Y boundary.</summary>
    public int ClipBottom;
    /// <summary>Active screen horizon Y scanline.</summary>
    public int HorizonY;
    /// <summary>Eye-space near culling threshold for world quads.</summary>
    public short NearCullThreshold;
}
