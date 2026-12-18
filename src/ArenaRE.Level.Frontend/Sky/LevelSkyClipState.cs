namespace ArenaRE;

/// <summary>Viewport clip rectangle and projection scale used by sky, celestial, and weather rendering.</summary>
public struct LevelSkyClipState
{
    /// <summary>Inclusive left clip X boundary.</summary>
    public int ClipLeft;
    /// <summary>Inclusive top clip Y boundary.</summary>
    public int ClipTop;
    /// <summary>Inclusive right clip X boundary.</summary>
    public int ClipRight;
    /// <summary>Inclusive bottom clip Y boundary.</summary>
    public int ClipBottom;
    /// <summary>Horizontal screen projection center.</summary>
    public ushort ViewCenterX;
    /// <summary>Horizontal perspective projection scale.</summary>
    public ushort ProjScaleX;
    /// <summary>Vertical perspective projection scale.</summary>
    public ushort ProjScaleY;
}
