namespace ArenaRE;

/// <summary>Active sky palette ramp buffer, dither image, light table, and daylight state.</summary>
public struct LevelSkyPaletteState
{
    /// <summary>792-byte wraparound RGB6 sky color ramp buffer.</summary>
    public byte[] SkyColorsBuf;
    /// <summary>Loaded sky color mode (-1 unloaded, 0 clear, 1 dreary).</summary>
    public int SkyColorsLoadedMode;
    /// <summary>Loaded sky dither mode (-1 unloaded, 0 morning, 1 afternoon).</summary>
    public int SkyDitherLoadedMode;
    /// <summary>Active sky palette window byte offset (0..765, or 0xFFFF unset).</summary>
    public ushort SkyPaletteWindow;
    /// <summary>Active sky light level (0xFFFF full day, 0x0000..0x0A00 twilight/night).</summary>
    public ushort SkyLightLevel;
    /// <summary>Whether full unshaded outdoor daylight is active.</summary>
    public bool IsFullDaylight;
    /// <summary>Currently loaded morning or afternoon dither pattern image.</summary>
    public ImgGraphic? ActiveDitherImage;
    /// <summary>Loaded normal light table for shading distant horizon objects.</summary>
    public LightTable? NormalLightTable;
}
