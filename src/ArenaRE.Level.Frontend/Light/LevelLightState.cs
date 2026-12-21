namespace ArenaRE;

/// <summary>Level-scoped lighting, point-light cache, outdoor day/night, and fog overlay state container.</summary>
[Level]
public class LevelLightState
{
    public const int InvalidKey = 0xFFFF;
    public const int SkyDitherPatternBytes = 800;
    public const byte OutdoorFogPresentBit = 0b0000_0001;
    public const byte OutdoorFogActiveBit = 0b0000_0010;
    public const byte FogBuiltBit = 0b1000_0000;
    public const ushort MovingSlotFreeX = 0x8000;

    private LevelLightTablesData tables = new()
    {
        TwilightLightLevels = new ushort[16],
        TwilightLampColors = new VgaRgb6[16],
        SinTable = new short[512],
        CosTable = new short[512],
    };
    private LevelLightListsData lists = new()
    {
        LevelLights = new PointLightSource[LevelLightConstants.MaxLevelLights],
        NearLights = new PointLightSource[LevelLightConstants.MaxNearLights],
        MovingLightSlots = new PointLightSource[LevelLightConstants.MaxMovingLightSlots],
        PackedMovingLights = new PointLightSource[LevelLightConstants.MaxMovingLightSlots],
        BehindFlags = new byte[LevelLightConstants.MaxNearLights + LevelLightConstants.MaxMovingLightSlots],
        NearLightCount = 1,
    };
    private LevelLightRangeState range = new()
    {
        NearLightCoarseKey = InvalidKey,
        LightReach = LevelLightConstants.DefaultLightReach,
        LightRowLimit = LevelLightConstants.DefaultLightRowLimit,
        LightRowDark = LevelLightConstants.DefaultLightRowDark,
        LightRowFar = LevelLightConstants.DefaultLightRowFar,
        PlayerLightRadius = LevelLightConstants.DefaultPlayerLightRadius,
    };
    private LevelLightCameraState camera;
    private LevelLightDayCycleState dayCycle = new()
    {
        SkyLightLevel = LevelLightConstants.FullDayLightLevel,
        SkyPaletteWindow = InvalidKey,
        DitherStateTag = InvalidKey,
    };
    private LevelLightSkyAssetsData skyAssets = new()
    {
        SkyColorsRgb6 = new byte[ArenaPalette.RawByteCount],
        SkyDitherPattern = new byte[SkyDitherPatternBytes],
        ActiveLampColor = LevelLightConstants.DayLampColor,
    };
    private LevelLightFogState fog = new()
    {
        CornerBase = new short[12],
        CornerRot = new short[12],
        NoiseMap = new ushort[LevelLightConstants.FogNoiseDim * LevelLightConstants.FogNoiseDim],
        Grid = new ushort[(LevelLightConstants.FogGridRows + 1) * LevelLightConstants.FogGridColumns],
        VertDeltas = new short[LevelLightConstants.FogGridColumns],
        ColRecip = (int)(0x100000000L / 39L),
        RayYScale = 1,
    };
    private LevelLightFogFlagsState fogFlags = new()
    {
        FogFillColor = LevelLightConstants.ClearFillColor,
    };

    /// <summary>Gets whether fog shading (<c>FOG.LGT</c>) is currently active.</summary>
    public bool IsFogActive => (fogFlags.LevelFogFlags & FogBuiltBit) != 0 || (fogFlags.OutdoorFogFlags & FogBuiltBit) != 0;

    /// <summary>Gets whether the outdoor 8x8 fog screen overlay is active.</summary>
    public bool IsFogOverlayActive => (fogFlags.OutdoorFogFlags & OutdoorFogActiveBit) != 0 && !dayCycle.IsFullDaylight;

    /// <summary>Gets mutable reference to light tables and trig arrays.</summary>
    public ref LevelLightTablesData Tables => ref tables;

    /// <summary>Gets mutable reference to static, near, and dynamic point-light storage.</summary>
    public ref LevelLightListsData Lists => ref lists;

    /// <summary>Gets mutable reference to shade cutoffs and player light range state.</summary>
    public ref LevelLightRangeState Range => ref range;

    /// <summary>Gets mutable reference to camera light position override and cold-start flag.</summary>
    public ref LevelLightCameraState Camera => ref camera;

    /// <summary>Gets mutable reference to 24-hour daylight and sky-step flags.</summary>
    public ref LevelLightDayCycleState DayCycle => ref dayCycle;

    /// <summary>Gets mutable reference to sky palette, dither, and lamp color state.</summary>
    public ref LevelLightSkyAssetsData SkyAssets => ref skyAssets;

    /// <summary>Gets mutable reference to fog raycast buffers and noise table.</summary>
    public ref LevelLightFogState Fog => ref fog;

    /// <summary>Gets mutable reference to fog flags, fill color, and scroll offsets.</summary>
    public ref LevelLightFogFlagsState FogFlags => ref fogFlags;
}
