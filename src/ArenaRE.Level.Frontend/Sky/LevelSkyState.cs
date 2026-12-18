namespace ArenaRE;

/// <summary>Shared level-scoped sky clip bounds, palette ramp, geography, celestial assets, and horizon tables.</summary>
[Level]
public class LevelSkyState
{
    /// <summary>Viewport clip rectangle and projection focal scales.</summary>
    public LevelSkyClipState Clip;
    /// <summary>Sky palette ramp buffer, dither image, and light state.</summary>
    public LevelSkyPaletteState Palette;
    /// <summary>Area, climate, weather, and day change-detection snapshot.</summary>
    public LevelSkyAreaSyncState AreaSync;
    /// <summary>Location latitude, province coordinates, and starfield seed.</summary>
    public LevelSkyGeoState Geo;
    /// <summary>Loaded celestial sprite graphics and flags.</summary>
    public LevelSkyCelestialAssets Celestials;
    /// <summary>Lunar phase caches and orbital screen positions.</summary>
    public LevelSkyMoonState Moons;
    /// <summary>Horizon mountain and cloud placement tables.</summary>
    public LevelSkyHorizonState Horizon;
    /// <summary>Distant volcano placement and assets.</summary>
    public LevelSkyVolcanoState Volcano;

    /// <summary>Initializes preallocated sky buffers and default classic viewport and sky state.</summary>
    public LevelSkyState()
    {
        InitClipAndPalette();
        InitCelestialsAndHorizon();
    }

    private void InitClipAndPalette()
    {
        Clip = new()
        {
            ClipLeft = 0,
            ClipTop = 0,
            ClipRight = LevelSkyConstants.DefaultClipRight,
            ClipBottom = LevelSkyConstants.DefaultClipBottom,
            ViewCenterX = LevelSkyConstants.DefaultViewCenterX,
            ProjScaleX = LevelSkyConstants.DefaultProjectionScale,
            ProjScaleY = LevelSkyConstants.DefaultProjectionScale,
        };
        Palette = new()
        {
            SkyColorsBuf = new byte[LevelSkyConstants.SkyColorTableBytes + LevelSkyConstants.SkyColorWrapBytes],
            SkyColorsLoadedMode = -1,
            SkyDitherLoadedMode = -1,
            SkyPaletteWindow = 0xFFFF,
            SkyLightLevel = LevelSkyConstants.FullDayLightLevel,
        };
        AreaSync = new()
        {
            LastAreaKind = (ArenaAreaKind)(-1),
            LastProvinceIndex = -1,
            LastLocationId = -1,
            LastLocationSeed = 0xFFFFFFFFu,
            LastClimateCode = 0xFF,
            LastSkyWeatherCode = 0xFF,
            LastSkyDay = -1,
        };
    }

    private void InitCelestialsAndHorizon()
    {
        Geo = new()
        {
            MoonLatitudeOffset = 13,
            AreaStarSeed = LevelSkyConstants.DefaultAreaStarSeed,
        };
        Celestials = new()
        {
            SimulateDosMoon2PhaseBug = true,
            StarImages = new ImgGraphic?[8],
            BoltSprites = new CfaGraphic?[LevelSkyConstants.LightningVariantCount],
        };
        Moons = new()
        {
            MoonPhaseDay = 0xFF,
            Moon1 = new() { ScreenX = 0xFFFF, FramePixels = [] },
            Moon2 = new() { ScreenX = 0xFFFF, FramePixels = [] },
        };
        Horizon = new()
        {
            SkyMountains = new SkyObjectEntry[LevelSkyConstants.MaxSkyObjectEntries],
            SkyClouds = new SkyObjectEntry[LevelSkyConstants.MaxSkyCloudEntries],
            PlacementRng = new(),
        };
    }
}
