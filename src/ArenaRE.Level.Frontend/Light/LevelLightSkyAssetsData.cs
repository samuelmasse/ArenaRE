namespace ArenaRE;

/// <summary>Outdoor sky gradient palette, half-day dither pattern, and active lamp color state.</summary>
public struct LevelLightSkyAssetsData
{
    public byte[] SkyColorsRgb6;
    public byte[] SkyDitherPattern;
    public bool SkyColorsLoaded;
    public bool SkyColorsDreary;
    public bool IsAfternoonDither;
    public VgaRgb6 ActiveLampColor;
}
