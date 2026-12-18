namespace ArenaRE;

/// <summary>Cached orbital screen position, dimensions, and phase pixels for one moon.</summary>
public struct LevelSkyMoonBody
{
    /// <summary>Projected screen X coordinate (0xFFFF when hidden).</summary>
    public ushort ScreenX;
    /// <summary>Projected screen Y coordinate.</summary>
    public ushort ScreenY;
    /// <summary>Phase sprite width in pixels.</summary>
    public ushort Width;
    /// <summary>Phase sprite height in pixels.</summary>
    public ushort Height;
    /// <summary>Unpacked 8-bit indexed pixels for the current lunar phase.</summary>
    public byte[] FramePixels;
}
