namespace ArenaRE;

/// <summary>Outdoor and level fog flags, fill color, and scroll coordinates owned by <see cref="LevelLightState"/>.</summary>
public struct LevelLightFogFlagsState
{
    public byte OutdoorFogFlags;
    public byte LevelFogFlags;
    public byte FogFillColor;
    public ushort FogScrollX;
    public ushort FogScrollY;
    public bool SuppressSkyGradientForStaleFog;
    public bool PreserveDrawPageForStaleFog;
    public bool IsFogOverlayApplied;
}
