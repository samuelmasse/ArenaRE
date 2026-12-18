namespace ArenaRE;

/// <summary>Outdoor 24-hour daylight, night-switch, and sky-step flags owned by <see cref="LevelLightState"/>.</summary>
public struct LevelLightDayCycleState
{
    public bool IsFullDaylight;
    public bool IsDaySwitchActive;
    public bool IsNightSwitchActive;
    public bool NeedsSkyObjectRebuild;
    public bool NeedsWaterRelight;
    public int SkyLightLevel;
    public int SkyPaletteWindow;
    public int DitherStateTag;
}
