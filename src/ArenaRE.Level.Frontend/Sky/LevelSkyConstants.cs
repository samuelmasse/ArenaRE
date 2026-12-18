namespace ArenaRE;

/// <summary>Constants and tables for classic sky palettes, celestials, horizons, weather, and hurt effects.</summary>
public static class LevelSkyConstants
{
    /// <summary>Standard 320-pixel indexed framebuffer row stride.</summary>
    public const int ScreenWidth = ClassicFramebuffer.Width;
    /// <summary>Unsigned 16-bit wraparound negative screen stride for diagonal shake shifts.</summary>
    public const ushort NegScreenWidth = 65536 - ScreenWidth;
    /// <summary>Unsigned 16-bit wraparound negative two for leftward snow drift.</summary>
    public const ushort NegTwo = 65534;
    /// <summary>Inclusive bottom row of the standard 320x147 3D viewport.</summary>
    public const int DefaultClipBottom = 146;
    /// <summary>Inclusive right column of the 320px screen.</summary>
    public const int DefaultClipRight = 319;
    /// <summary>Horizontal projection center for the 0..319 viewport.</summary>
    public const ushort DefaultViewCenterX = 159;
    /// <summary>Default perspective projection focal scale.</summary>
    public const ushort DefaultProjectionScale = 160;
    /// <summary>512-unit compass angle bitmask.</summary>
    public const ushort AngleMask = 0x01FF;
    /// <summary>Half-radius scalar for distant sky circle placement (doubled to 20,000).</summary>
    public const ushort SkyCircleScale = 10000;
    /// <summary>Celestial sphere radius of the sun.</summary>
    public const ushort SunSphereRadius = 0x3A98;
    /// <summary>Minimum rotated camera depth for celestial bodies.</summary>
    public const short CelestialMinDepth = 0x03E8;
    /// <summary>Minimum rotated camera depth for horizon mountains, clouds, volcano, and lightning.</summary>
    public const short SkyObjectMinDepth = 0x0064;
    /// <summary>Number of generated starfield entries.</summary>
    public const int StarFieldCount = 40;
    /// <summary>Maximum number of points in the star cluster pool.</summary>
    public const int StarClusterPoolCapacity = 250;
    /// <summary>Number of diagonal rain streaks simulated and drawn.</summary>
    public const int RainParticleCount = 60;
    /// <summary>Number of drifting snowflakes simulated and drawn.</summary>
    public const int SnowParticleCount = 100;
    /// <summary>Number of lightning bolt sprite variants.</summary>
    public const int LightningVariantCount = 6;
    /// <summary>Number of frames in each lightning strike sequence.</summary>
    public const int LightningFrameCount = 3;
    /// <summary>Palette index used to draw slanted rain streaks.</summary>
    public const byte RainPixelColor = 0x67;
    /// <summary>Palette index used to draw drifting snowflakes.</summary>
    public const byte SnowPixelColor = 0x10;
    /// <summary>Palette index used to fill the upper sky during active fog.</summary>
    public const byte FogFillColor = 0x64;
    /// <summary>Palette index used by cross-hatch hurt flash overlay.</summary>
    public const byte CrossHatchHurtColor = 0x8A;
    /// <summary>First VGA DAC palette index updated for the 8-band sky gradient.</summary>
    public const int SkyPaletteStartIndex = 1;
    /// <summary>Number of VGA DAC sky gradient entries.</summary>
    public const int SkyPaletteEntryCount = 8;
    /// <summary>VGA DAC palette index updated for outdoor street-lamp glow.</summary>
    public const int StreetLampPaletteIndex = 0x71;
    /// <summary>SkyTime sunrise threshold (06:00).</summary>
    public const ushort SunriseSkyTime = 0x0100;
    /// <summary>SkyTime full-daylight start threshold.</summary>
    public const ushort DayStartSkyTime = 0x0110;
    /// <summary>SkyTime noon midpoint (12:00).</summary>
    public const ushort NoonSkyTime = 0x0200;
    /// <summary>SkyTime full-daylight end threshold.</summary>
    public const ushort DayEndSkyTime = 0x02F0;
    /// <summary>SkyTime sunset threshold (18:00).</summary>
    public const ushort SunsetSkyTime = 0x0300;
    /// <summary>Sky light level sentinel during full daylight.</summary>
    public const ushort FullDayLightLevel = 0xFFFF;
    /// <summary>Sky light level at full night (shade row 10).</summary>
    public const ushort NightLightLevel = 0x0A00;
    /// <summary>Morrowind province index for Red Mountain volcano landmark.</summary>
    public const int VolcanoProvince = 3;
    /// <summary>Morrowind province-local X coordinate of Red Mountain.</summary>
    public const ushort VolcanoWorldX = 0x0084;
    /// <summary>Morrowind province-local Y coordinate of Red Mountain.</summary>
    public const ushort VolcanoWorldY = 0x0034;
    /// <summary>Octagonal distance threshold selecting far static volcano image.</summary>
    public const ushort VolcanoFarDistance = 0x0096;
    /// <summary>No volcano visible in current province or area.</summary>
    public const byte VolcanoModeNone = 0;
    /// <summary>Near animated volcano mode.</summary>
    public const byte VolcanoModeNearDfa = 2;
    /// <summary>Far static volcano mode.</summary>
    public const byte VolcanoModeFarImg = 3;
    /// <summary>Hurt-display mode 0: normal slanted roll shake.</summary>
    public const int HurtModeNormalRoll = 0;
    /// <summary>Hurt-display mode 1: amplified slanted roll shake.</summary>
    public const int HurtModeSevereRoll = 1;
    /// <summary>Hurt-display mode 2: single-frame red cross-hatch checkerboard.</summary>
    public const int HurtModeCrossHatch = 2;
    /// <summary>Hurt-display mode 3: hurt visual effects disabled.</summary>
    public const int HurtModeOff = 3;
    /// <summary>Primary moon sphere Y orbital start coordinate.</summary>
    public const ushort Moon1SphereY = 0xE0C0;
    /// <summary>Primary moon sphere Z orbital start coordinate.</summary>
    public const ushort Moon1SphereZ = 0x0000;
    /// <summary>Secondary moon sphere Y orbital start coordinate.</summary>
    public const ushort Moon2SphereY = 0xD120;
    /// <summary>Secondary moon sphere Z orbital start coordinate.</summary>
    public const ushort Moon2SphereZ = 0x0BB8;
    /// <summary>Primary moon latitude offset.</summary>
    public const ushort Moon1Latitude = 0x001E;
    /// <summary>Secondary moon latitude offset.</summary>
    public const ushort Moon2Latitude = 0x002D;
    /// <summary>Phase day offset between primary and secondary moons.</summary>
    public const ushort Moon2PhaseDayShift = 0x000E;
    /// <summary>32-day lunar phase mask.</summary>
    public const ushort MoonPhaseMask = 0x001F;
    /// <summary>RGB6 channel upper bound for sky pixels dark enough to reveal stars.</summary>
    public const byte DarkSkyChannelLimit = 0x10;
    /// <summary>Base palette index for procedural star cluster pixels.</summary>
    public const ushort StarClusterColorBase = 0x0040;
    /// <summary>Number of sequential palette entries used by star cluster pixels.</summary>
    public const ushort StarClusterColorCount = 10;
    /// <summary>Main sky color ramp size in bytes (256 RGB6 entries).</summary>
    public const int SkyColorTableBytes = 0x0300;
    /// <summary>Wraparound padding bytes appended after the sky color ramp.</summary>
    public const int SkyColorWrapBytes = 0x0018;
    /// <summary>Number of rows in the 8x100 sky band dither pattern.</summary>
    public const int DitherRowCount = 100;
    /// <summary>Row width in bytes of the sky band dither pattern.</summary>
    public const int DitherRowStride = 8;
    /// <summary>Left/bottom pixel margin for raindrop bounds checks.</summary>
    public const int RainMarginPx = 8;
    /// <summary>Bottom vertical inset for weather spawn spans.</summary>
    public const int WeatherBottomInset = 0x0014;
    /// <summary>Bottom margin for snowflake bounds checks.</summary>
    public const int SnowBottomMarginPx = 4;
    /// <summary>Remaining-flake threshold for fast large snowflakes.</summary>
    public const int SnowBandLargeMin = 0x0050;
    /// <summary>Remaining-flake threshold for medium large snowflakes.</summary>
    public const int SnowBandMidMin = 0x0032;
    /// <summary>Remaining-drop threshold for fast raindrops.</summary>
    public const int RainBandFastMin = 0x0028;
    /// <summary>Remaining-drop threshold for medium raindrops.</summary>
    public const int RainBandMidMin = 0x0014;
    /// <summary>RNG threshold triggering horizontal snow drift reversal.</summary>
    public const ushort SnowDriftFlipThreshold = 0x3A98;
    /// <summary>Safety cap on precipitation respawn retries per particle.</summary>
    public const int MaxPrecipRespawns = 64;
    /// <summary>RNG upper bound triggering spontaneous thunderstorm lightning.</summary>
    public const ushort BoltSpawnRollMax = 0x07D0;
    /// <summary>Viewport row count covered by the cross-hatch hurt flash.</summary>
    public const int ViewportFlashRows = 0x0092;
    /// <summary>8-pixel horizontal groups per row in the cross-hatch hurt flash.</summary>
    public const int ViewportFlashGroupsPerRow = 40;
    /// <summary>Header size in bytes of raw animated delta frame files.</summary>
    public const int DfaHeaderBytes = 10;
    /// <summary>Maximum placed horizon mountain entries.</summary>
    public const int MaxSkyObjectEntries = 16;
    /// <summary>Maximum placed sky cloud entries.</summary>
    public const int MaxSkyCloudEntries = 16;
    /// <summary>Default area starfield RNG seed.</summary>
    public const uint DefaultAreaStarSeed = 0x12345679u;

    /// <summary>Relative framebuffer offsets forming one 8-pixel wind-slanted rain streak.</summary>
    public static readonly ushort[] RainStreakOffsets = [0x0000, 0x0140, 0x027F, 0x03BF, 0x04FF, 0x063E, 0x077E, 0x08BE];
}
