namespace ArenaRE;

/// <summary>Playthrough-scoped Tamriel geography, active location, building directory, weather, and CITYDATA state.</summary>
[World]
public class WorldGeography(AppArenaContent content)
{
    /// <summary>Canonical MIF filename for the opening Imperial Dungeons.</summary>
    public const string StartDungeonMif = "START.MIF";
    /// <summary>Display name for the opening Imperial Dungeons.</summary>
    public const string StartDungeonName = "Imperial Dungeons";
    /// <summary>Number of Tamriel regional weather slots (9 provinces x 4 quadrants).</summary>
    public const int WeatherProvinceSlots = 36;
    /// <summary>Default 2x2 wilderness chunk origin coordinate.</summary>
    public const int DefaultWildOrigin = 0x001F;
    /// <summary>Location kind: walled city-state (0).</summary>
    public const int LocationKindCity = 0;
    /// <summary>Location kind: town (1).</summary>
    public const int LocationKindTown = 1;
    /// <summary>Location kind: village (2).</summary>
    public const int LocationKindVillage = 2;
    /// <summary>Location kind: dungeon (3).</summary>
    public const int LocationKindDungeon = 3;
    /// <summary>Building kind: Palace (1).</summary>
    public const int BuildingKindPalace = 1;
    /// <summary>Building kind: House (2).</summary>
    public const int BuildingKindHouse = 2;
    /// <summary>Building kind: Noble House (3).</summary>
    public const int BuildingKindNobleHouse = 3;
    /// <summary>Building kind: Tavern or Inn (4).</summary>
    public const int BuildingKindTavern = 4;
    /// <summary>Building kind: Temple (5).</summary>
    public const int BuildingKindTemple = 5;
    /// <summary>Building kind: Equipment Store (6).</summary>
    public const int BuildingKindEquipmentStore = 6;
    /// <summary>Building kind: Mages Guild (7).</summary>
    public const int BuildingKindMagesGuild = 7;
    /// <summary>Building kind: Crypt (8).</summary>
    public const int BuildingKindCrypt = 8;
    /// <summary>Building kind: Tower (11).</summary>
    public const int BuildingKindTower = 11;
    /// <summary>Outdoor weather code: clear skies (0x00).</summary>
    public const byte WeatherClear = 0x00;
    /// <summary>Outdoor weather code: overcast (0x01).</summary>
    public const byte WeatherOvercast = 0x01;
    /// <summary>Outdoor weather code: dry or light snow (0x02).</summary>
    public const byte WeatherDrySnow = 0x02;
    /// <summary>Outdoor weather code: rain or storm (0x81).</summary>
    public const byte WeatherRain = 0x81;
    /// <summary>Outdoor weather code: heavy snow (0x82).</summary>
    public const byte WeatherHeavySnow = 0x82;
    /// <summary>TERRAIN.IMG climate index for desert terrain (converts snow to rain without thunder).</summary>
    public const byte ClimateDesert = 3;

    private readonly WorldLocationState location = new();
    private readonly WorldPlaceState place = new();
    private readonly WorldOutdoorReturn outdoor = new();
    private readonly WorldWeatherState weather = new();
    private readonly List<CityBuildingInfo> cityBuildings = [];
    private CityDataTable? cityData;
    private int lastCityReserveListIndex = -1;

    /// <summary>Gets the active Tamriel region, settlement, MIF filename, and seed state.</summary>
    public WorldLocationState Location => location;
    /// <summary>Gets the active building interior, floor level, city seed, break-in, and direction-query state.</summary>
    public WorldPlaceState Place => place;
    /// <summary>Gets the saved outdoor return anchor, gate exit nudge, and wilderness chunk origin.</summary>
    public WorldOutdoorReturn Outdoor => outdoor;
    /// <summary>Gets the 36-zone weather forecast and active outdoor weather flags.</summary>
    public WorldWeatherState Weather => weather;
    /// <summary>Gets the generated city building directory (taverns, temples, stores, guilds, palace).</summary>
    public List<CityBuildingInfo> CityBuildings => cityBuildings;
    /// <summary>Gets the loaded 9-province CITYDATA table.</summary>
    public CityDataTable? CityData => cityData;
    /// <summary>Gets a reference to the most recent non-Imperial city block reservation list index.</summary>
    public ref int LastCityReserveListIndex => ref lastCityReserveListIndex;
    /// <summary>Gets the daily zone weather code (0..7) for the active sub-region.</summary>
    public byte CurrentWeather => weather.GetRegionWeather(location.ActiveRegionSlot);

    /// <summary>Computes the 0..35 province quadrant byte for local map coordinates.</summary>
    public static byte ComputeRegionQuadrant(int localX, int localY, int provinceIndex)
    {
        var qx = (short)localX >= 160 ? 1 : 0;
        var qy = (short)localY >= 100 ? 2 : 0;
        return (byte)Math.Clamp(qx + qy + (provinceIndex << 2), 0, WeatherProvinceSlots - 1);
    }

    /// <summary>Loads CITYDATA.65 / CITYDATA.64 from the mounted archive.</summary>
    public void LoadCityData()
    {
        if (!content.IsLoaded)
            return;

        if (content.Archive.TryReadAllBytes("CITYDATA.65", out var raw)
            || content.Archive.TryReadAllBytes("CITYDATA.64", out raw))
            cityData = CityDataTable.Parse(raw);
    }

    /// <summary>Configures geography for a fresh game inside the Imperial Dungeons (START.MIF).</summary>
    public void EnterStartDungeon()
    {
        location.EnterStartDungeon();
        place.Reset();
        outdoor.Reset();
        weather.ResetActive();
        cityBuildings.Clear();
        lastCityReserveListIndex = -1;
    }

    /// <summary>Rerolls the 36-slot daily regional weather table using <paramref name="rng"/> for month 0.</summary>
    public void RollDailyWeather(ArenaRng rng) => RollDailyWeather(rng, 0);

    /// <summary>Rerolls the 36-slot daily regional weather table for <paramref name="monthIndex"/>.</summary>
    public void RollDailyWeather(ArenaRng rng, int monthIndex) =>
        weather.RollDailyWeather(rng, monthIndex, content.Catalog.Tables.World);

    /// <summary>Resolves outdoor weather code, fog, and thunder from the current zone weather.</summary>
    public void ApplyOutdoorWeather(ArenaRng rng, int dayOfMonth) =>
        weather.ApplyOutdoorWeather(rng, dayOfMonth, CurrentWeather);

    /// <summary>Returns the province name for <paramref name="provinceIndex"/>.</summary>
    public string GetProvinceName(int provinceIndex)
    {
        if (cityData != null && (uint)provinceIndex < (uint)cityData.Provinces.Count)
            return cityData.Provinces[provinceIndex].Name;

        if (provinceIndex == 8)
            return "Imperial Province";

        var races = content.Catalog.Characters.Races;
        return (uint)provinceIndex < (uint)races.Count ? races[provinceIndex].ProvinceName : "Tamriel";
    }

    /// <summary>Builds a <see cref="CityBuildingDirectory"/> snapshot from <see cref="CityBuildings"/>.</summary>
    public CityBuildingDirectory BuildCityBuildingDirectory()
    {
        var taverns = new List<uint>();
        var temples = new List<uint>();
        var stores = new List<uint>();
        ushort palaceSquare = 0;
        ushort specialSquare = 0;

        for (var i = 0; i < cityBuildings.Count; i++)
        {
            var b = cityBuildings[i];
            var tileXY = (uint)(((b.Tile.Y & 0xFF) << 8) | (b.Tile.X & 0xFF));
            var entry = b.PlaceSeed.PlaceRecordWord != 0u
                ? b.PlaceSeed.PlaceRecordWord
                : (uint)(((b.PriceFactor & 0xFF) << 24) | ((b.ShopLevel & 0xFF) << 16)) | tileXY;

            switch (b.BuildingKind)
            {
                case BuildingKindTavern:
                    taverns.Add(entry);
                    break;
                case BuildingKindTemple:
                    temples.Add(entry);
                    break;
                case BuildingKindEquipmentStore:
                    stores.Add(entry);
                    break;
                case BuildingKindMagesGuild:
                    if (palaceSquare == 0)
                        palaceSquare = b.PlaceSeed.EncodedSquare != 0 ? b.PlaceSeed.EncodedSquare : (ushort)tileXY;

                    break;
                case BuildingKindPalace:
                    if (specialSquare == 0)
                        specialSquare = b.PlaceSeed.EncodedSquare != 0 ? b.PlaceSeed.EncodedSquare : (ushort)tileXY;

                    break;
            }
        }

        return new(taverns, temples, stores, palaceSquare, specialSquare);
    }
}
