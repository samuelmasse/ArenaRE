namespace ArenaRE;

/// <summary>Distant Red Mountain volcano mode, horizon coordinates, animation counter, and assets.</summary>
public struct LevelSkyVolcanoState
{
    /// <summary>Active volcano visibility mode (none, near animated, or far static).</summary>
    public byte VolcanoMode;
    /// <summary>Sky circle X coordinate of the volcano.</summary>
    public ushort VolcanoPosX;
    /// <summary>Sky circle Y coordinate of the volcano.</summary>
    public ushort VolcanoPosY;
    /// <summary>PIT-tick animation counter for near animated volcano frames.</summary>
    public uint VolcanoFrameCounter;
    /// <summary>Decoded near animated volcano asset.</summary>
    public DfaGraphic? VolcanoNearDfa;
    /// <summary>Decoded far static volcano image.</summary>
    public ImgGraphic? VolcanoFarImg;
}
