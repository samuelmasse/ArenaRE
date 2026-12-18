namespace ArenaRE;

/// <summary>Per-frame daylight status, light row limits, and ambient sky light level.</summary>
public struct FrameLightContext
{
    /// <summary>Whether full unshaded outdoor daylight is active.</summary>
    public bool IsFullDaylight;
    /// <summary>Maximum visible shade row limit.</summary>
    public int LightRowLimit;
    /// <summary>Darkest solid-fill shade row.</summary>
    public int LightRowDark;
    /// <summary>Current ambient 8.8 sky light level.</summary>
    public int SkyLightLevel;
}
