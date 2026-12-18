namespace ArenaRE;

/// <summary>Placed distant horizon mountain or sky cloud sprite on the sky circle.</summary>
public struct SkyObjectEntry
{
    /// <summary>Decoded sprite graphic.</summary>
    public ImgGraphic? Image;
    /// <summary>Sky circle X coordinate.</summary>
    public ushort PosX;
    /// <summary>Sky circle Y coordinate.</summary>
    public ushort PosY;
    /// <summary>Cloud vertical screen offset (0..63; unused for mountains).</summary>
    public ushort CloudY;
}
