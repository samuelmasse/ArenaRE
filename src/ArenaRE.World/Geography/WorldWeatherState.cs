namespace ArenaRE;

/// <summary>Regional 36-zone weather forecast, active outdoor weather flags, fog, and thunder state.</summary>
public class WorldWeatherState
{
    private const ushort WeatherRollFogThreshold = 0x3E80;
    private const ushort WeatherRollThunderThreshold = 0x5DC0;
    private const byte OutdoorFogPresentBit = 0x01;
    private const byte OutdoorFogActiveBit = 0x02;

    private readonly byte[] weatherByRegion = new byte[WorldGeography.WeatherProvinceSlots];
    private byte climateCode;
    private byte activeWeatherCode;
    private bool isOutdoorFog;
    private byte outdoorFogWantedFlags;
    private bool hasThunder;

    /// <summary>Gets the 36-slot regional weather zone table.</summary>
    public Span<byte> WeatherByRegion => weatherByRegion;

    /// <summary>Gets a reference to the TERRAIN.IMG climate index for the active location (3 = desert).</summary>
    public ref byte ClimateCode => ref climateCode;
    /// <summary>Gets a reference to the resolved outdoor weather code (0x00, 0x01, 0x02, 0x81, 0x82).</summary>
    public ref byte ActiveWeatherCode => ref activeWeatherCode;
    /// <summary>Gets a reference to whether outdoor fog is active.</summary>
    public ref bool IsOutdoorFog => ref isOutdoorFog;
    /// <summary>Gets a reference to the persisted outdoor fog flags (present and overlay bits) carried into indoor fog transitions.</summary>
    public ref byte OutdoorFogWantedFlags => ref outdoorFogWantedFlags;
    /// <summary>Gets a reference to whether thunder and lightning are active during outdoor rain.</summary>
    public ref bool HasThunder => ref hasThunder;

    /// <summary>Returns the daily zone weather code (0..7) for regional slot <paramref name="regionSlot"/> (0..35).</summary>
    public byte GetRegionWeather(int regionSlot) =>
        weatherByRegion[Math.Clamp(regionSlot, 0, WorldGeography.WeatherProvinceSlots - 1)];

    /// <summary>Resets active outdoor climate, weather, fog, and thunder to clear skies.</summary>
    public void ResetActive()
    {
        climateCode = 0;
        activeWeatherCode = WorldGeography.WeatherClear;
        isOutdoorFog = false;
        outdoorFogWantedFlags = 0;
        hasThunder = false;
    }

    /// <summary>Rerolls the 36-slot daily regional weather table for <paramref name="monthIndex"/>.</summary>
    public void RollDailyWeather(ArenaRng rng, int monthIndex, WorldTables worldTables)
    {
        var month = monthIndex >= 12 || monthIndex < 0 ? 0 : monthIndex;
        int seasonGroup = worldTables.WeatherSeasonGroups[month];

        for (var regionIdx = 0; regionIdx < weatherByRegion.Length; regionIdx++)
        {
            var roll = rng.RollCappedDice(100);
            var slot = roll > 89 ? 4 : roll > 69 ? 3 : roll < 10 ? 0 : roll < 30 ? 1 : 2;
            var climate = worldTables.RegionClimates[regionIdx];
            weatherByRegion[regionIdx] = worldTables.WeatherSeasonTables[climate][seasonGroup * 5 + slot];
        }
    }

    /// <summary>Resolves outdoor weather code, fog, and thunder from <paramref name="zoneWeather"/>.</summary>
    public void ApplyOutdoorWeather(ArenaRng rng, int dayOfMonth, byte zoneWeather)
    {
        var firstRoll = rng.Next();
        var quarterFog = (dayOfMonth & 0x03) == 0;
        var (fog, pickedWeather) = ResolveZoneWeather(zoneWeather, quarterFog, firstRoll);

        isOutdoorFog = fog;
        outdoorFogWantedFlags = fog
            ? (byte)(OutdoorFogPresentBit | ((dayOfMonth & 0x08) != 0 ? OutdoorFogActiveBit : 0))
            : (byte)0;
        activeWeatherCode = pickedWeather;

        // Desert climate turns snow into rain without rolling thunder against the overridden value.
        if (climateCode == WorldGeography.ClimateDesert
            && (pickedWeather == WorldGeography.WeatherHeavySnow || pickedWeather == WorldGeography.WeatherDrySnow))
        {
            activeWeatherCode = WorldGeography.WeatherRain;
        }

        hasThunder = pickedWeather == WorldGeography.WeatherRain && rng.Next() <= WeatherRollThunderThreshold;
    }

    /// <summary>Advances <paramref name="rng"/> for pre-level weather-drop initialization (100 heavy-snow flakes x 3 rolls).</summary>
    public void ConsumePreLevelWeatherDropInitRng(ArenaRng rng)
    {
        if (activeWeatherCode != WorldGeography.WeatherHeavySnow)
            return;

        for (var i = 0; i < 300; i++)
            rng.Next();
    }

    private static (bool Fog, byte Weather) ResolveZoneWeather(byte zoneWeather, bool quarterFog, ushort firstRoll) =>
        zoneWeather switch
        {
            0 => (false, WorldGeography.WeatherClear),
            1 or 6 => (true, WorldGeography.WeatherOvercast),
            2 => (quarterFog, WorldGeography.WeatherRain),
            3 => (quarterFog, WorldGeography.WeatherHeavySnow),
            4 => (true, WorldGeography.WeatherDrySnow),
            5 => (true, WorldGeography.WeatherRain),
            7 => (firstRoll < WeatherRollFogThreshold, WorldGeography.WeatherDrySnow),
            _ => (true, WorldGeography.WeatherOvercast),
        };
}
