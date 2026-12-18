namespace ArenaRE;

/// <summary>Classic lighting, 24-hour sky clock, street-lamp, and outdoor fog constants.</summary>
public static class LevelLightConstants
{
    /// <summary>Default player personal light radius in world units (320).</summary>
    public const int DefaultPlayerLightRadius = 0x0140;
    /// <summary>Cold-start player light radius active on Frame 0 before physics steps (512).</summary>
    public const int ColdStartPlayerLightRadius = 0x0200;
    /// <summary>Cold-start shade row limit active on Frame 0 (13).</summary>
    public const int ColdStartLightRowLimit = 13;
    /// <summary>Cold-start darkest textured shade row active on Frame 0 (12).</summary>
    public const int ColdStartLightRowDark = 12;
    /// <summary>Base radius added to shifted Light spell strength (512).</summary>
    public const int SpellLightBaseRadius = 0x0200;
    /// <summary>Player light radius clamp while fog is active (640).</summary>
    public const int FogPlayerLightRadius = 0x0280;
    /// <summary>Default near-light search reach in world units (2048).</summary>
    public const int DefaultLightReach = 0x0800;
    /// <summary>Timed spell flag bit for active Light spell.</summary>
    public const ushort TimedSpellFlagLight = 0b0000_0001_0000_0000;
    /// <summary>Maximum concurrent dynamic transient moving light slots (32).</summary>
    public const int MaxMovingLightSlots = 32;
    /// <summary>Maximum static level lights stored from map and flat sources (512).</summary>
    public const int MaxLevelLights = 512;
    /// <summary>Maximum near lights cached around the player (256).</summary>
    public const int MaxNearLights = 256;
    /// <summary>Default maximum visible shade row threshold (14).</summary>
    public const int DefaultLightRowLimit = 14;
    /// <summary>Default darkest textured shade row (13).</summary>
    public const int DefaultLightRowDark = 13;
    /// <summary>Default out-of-range far shade row (14).</summary>
    public const int DefaultLightRowFar = 14;
    /// <summary>Maximum valid shade row index in an expanded 15-row light table (14).</summary>
    public const int MaxShadeRow = LightTable.ExpandedRowCount - 1;
    /// <summary>Default 8.8 checkerboard lighting dither bias.</summary>
    public const int DitherBias88 = 0x0140;
    /// <summary>SkyTime sunrise transition start (256, 06:00).</summary>
    public const int SunriseStartTime = 0x0100;
    /// <summary>SkyTime full daylight start (272).</summary>
    public const int DayStartTime = 0x0110;
    /// <summary>SkyTime solar noon (512, 12:00).</summary>
    public const int NoonTime = 0x0200;
    /// <summary>SkyTime full daylight end (752).</summary>
    public const int DayEndTime = 0x02F0;
    /// <summary>SkyTime sunset transition end (768, 18:00).</summary>
    public const int SunsetEndTime = 0x0300;
    /// <summary>Night sky light level in 8.8 fixed point (row 10).</summary>
    public const int NightSkyLightLevel = 0x0A00;
    /// <summary>Full daylight sentinel light level.</summary>
    public const int FullDayLightLevel = 0xFFFF;
    /// <summary>Outdoor behind-wall occlusion row penalty (2).</summary>
    public const int OutdoorBehindWallPenalty = 2;
    /// <summary>Indoor behind-wall occlusion row penalty (8).</summary>
    public const int IndoorBehindWallPenalty = 8;
    /// <summary>Wall plane high-byte marker identifying a flat sprite placed in the wall plane.</summary>
    public const byte WallFlatMarker = 0x80;
    /// <summary>City lit street-lamp flat index.</summary>
    public const byte StreetLampLitFlat = 0x1D;
    /// <summary>City unlit daytime street-lamp flat index.</summary>
    public const byte StreetLampUnlitFlat = 0x1E;
    /// <summary>City night street-lamp point light radius (896).</summary>
    public const ushort StreetLampRadius = 0x0380;
    /// <summary>VGA DAC palette index updated for street lamps and fog glow.</summary>
    public const int LampPaletteIndex = 0x71;
    /// <summary>First VGA DAC palette index of the 8-entry outdoor sky gradient.</summary>
    public const int SkyPaletteStartIndex = 1;
    /// <summary>Number of VGA DAC entries updated by the sliding sky gradient.</summary>
    public const int SkyPaletteEntryCount = 8;
    /// <summary>Clear-weather dark fill palette index.</summary>
    public const byte ClearFillColor = LightTable.DefaultDarkFillColor;
    /// <summary>Fog-weather fill palette index.</summary>
    public const byte FogFillColorValue = LightTable.FogFillColor;
    /// <summary>Fog screen-pass grid width in 8-pixel cells (40).</summary>
    public const int FogGridColumns = 40;
    /// <summary>Fog screen-pass grid height in 8-pixel rows (25).</summary>
    public const int FogGridRows = 25;
    /// <summary>Fog noise map dimension in texels (128x128).</summary>
    public const int FogNoiseDim = 128;
    /// <summary>Horizon fallback 8.8 shade value when a fog ray hits zero denominator.</summary>
    public const ushort FogHorizonFallbackShade = 0x0C00;

    /// <summary>Night warm amber street-lamp glow written to VGA DAC <c>0x71</c>.</summary>
    public static readonly VgaRgb6 NightLampColor = new(0x3F, 0x29, 0x00);
    /// <summary>Fog neutral grey glow written to VGA DAC <c>0x71</c>.</summary>
    public static readonly VgaRgb6 FogLampColor = new(0x22, 0x22, 0x25);
    /// <summary>Daytime extinguished lamp color written to VGA DAC <c>0x71</c>.</summary>
    public static readonly VgaRgb6 DayLampColor = new(0x00, 0x00, 0x00);
}
