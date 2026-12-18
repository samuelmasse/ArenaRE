namespace ArenaRE;

/// <summary>Resolves city location metadata, TERRAIN.IMG climate, outdoor INF descriptors, and Start Dungeon exit cities.</summary>
[Level]
public class LevelCityLocationBuilder(
    AppArenaContent content,
    WorldSession session)
{
    private const ushort GameFlagWildDungeon = 0b0000_0000_1000_0000;
    private const ushort GameFlagDayActive = 0b0000_0010_0000_0000;
    private const ushort LevelFlagWilderness = 0b0000_0010_0000_0000;

    private byte[]? terrainImgCache;

    /// <summary>Builds the complete location record for a settlement from CITYDATA, templates, and TERRAIN.IMG.</summary>
    public CityLocationInfo BuildCityLocation(int provinceIndex, int locationId) =>
        BuildCityLocation(provinceIndex, locationId, null);

    /// <summary>Builds the complete location record for a settlement with an optional climate override.</summary>
    public CityLocationInfo BuildCityLocation(int provinceIndex, int locationId, byte? climateOverride)
    {
        var isImperial = provinceIndex == CityLocationRules.ImperialProvinceIndex
            || locationId == CityLocationRules.ImperialCityLocationId;
        var resolvedProvince = isImperial
            ? CityLocationRules.ImperialProvinceIndex
            : CityLocationRules.ResolveLocationIdLow(provinceIndex, locationId) >> 5;
        var locationIdLow = isImperial
            ? (byte)0
            : CityLocationRules.ResolveLocationIdLow(provinceIndex, locationId);
        var packedLocationId = isImperial ? CityLocationRules.ImperialCityLocationId : locationIdLow;
        var localIndex = locationIdLow & 0x1F;
        var template = CityLocationRules.SelectCityTemplate(resolvedProvince, packedLocationId, content.Catalog.Tables.World);

        var cityData = GetActiveCityData();
        ResolveCityDataRecord(cityData, resolvedProvince, localIndex, isImperial, out var locName, out var localPos, out var locFlags);

        var quadrant = WorldGeography.ComputeRegionQuadrant(localPos.X, localPos.Y, resolvedProvince);
        var climate = climateOverride ?? LookupCityClimate(localPos.X, localPos.Y, cityData, resolvedProvince);
        var coords = CityLocationRules.ComputeLocationCoords(localPos, locFlags, resolvedProvince, climate, quadrant, cityData);
        var identity = new CityLocationIdentity(
            resolvedProvince,
            packedLocationId,
            locationIdLow,
            localIndex,
            locName,
            template.LocationKind,
            template.GridDimension,
            locFlags);
        return new(identity, coords, template);
    }

    /// <summary>Computes the home-province exit city for <paramref name="raceIndex"/> when escaping the Start Dungeon.</summary>
    public StartDungeonExitCityInfo ComputeStartDungeonExitCity(int raceIndex)
    {
        var race = Math.Clamp(raceIndex, 0, 7);
        var player = session.Player;
        byte homeLocationId;

        if (player.Identity.RaceIndex == race
            && (player.Identity.HomeLocationId >> 5) == race
            && !(race == 7 && (player.Identity.HomeLocationId & 0x1F) == 31))
        {
            homeLocationId = player.Identity.HomeLocationId;
        }
        else
        {
            var localCount = race == 7 ? 31 : 32;
            homeLocationId = (byte)(race * 32 + session.Rng.RollExclusive(localCount));
        }

        var location = BuildCityLocation(race, homeLocationId);
        var weather = session.Geography.Weather.ActiveWeatherCode;

        if (location.Coords.ClimateCode == WorldGeography.ClimateDesert
            && (weather == WorldGeography.WeatherHeavySnow || weather == WorldGeography.WeatherDrySnow))
        {
            weather = WorldGeography.WeatherRain;
        }

        var cityInf = CityLocationRules.SelectOutdoorInfName(
            false,
            location.Coords.ClimateCode,
            weather,
            content.Catalog.Tables.Domains.LevelSim.WorldGen);
        return new(race, location.Identity.ProvinceIndex, homeLocationId, location, cityInf);
    }

    /// <summary>Configures world geography and weather for the player's home-province exit city upon escaping START.MIF.</summary>
    public StartDungeonExitCityInfo SetupStartDungeonExitCity()
    {
        var exitInfo = ComputeStartDungeonExitCity(session.Player.Identity.RaceIndex);
        session.Player.Identity.HomeLocationId = exitInfo.HomeLocationId;

        var loc = exitInfo.Location;
        var geo = session.Geography;
        ApplyLocationToGeography(loc, ArenaAreaKind.City);
        geo.Place.CurrentFloorLevel = 0;
        geo.Place.BuildingKind = 0;
        geo.Place.ActiveBuildingIndex = -1;
        geo.Outdoor.AreaKind = ArenaAreaKind.City;
        geo.Outdoor.MifName = loc.Template.TemplateMifName;
        geo.Outdoor.WildBlockOrigin = new(WorldGeography.DefaultWildOrigin, WorldGeography.DefaultWildOrigin);

        session.State.Flags.GameFlags = (ushort)(session.State.Flags.GameFlags & ~(GameFlagWildDungeon | GameFlagDayActive));
        session.State.Save.Meta.SavedLevelFlags = (ushort)(session.State.Save.Meta.SavedLevelFlags & ~LevelFlagWilderness);

        var cityInf = CityLocationRules.SelectOutdoorInfName(
            false,
            loc.Coords.ClimateCode,
            geo.Weather.ActiveWeatherCode,
            content.Catalog.Tables.Domains.LevelSim.WorldGen);
        session.State.Save.Meta.SavedInfName = cityInf;
        return exitInfo with { CityInfName = cityInf };
    }

    /// <summary>Writes resolved settlement metadata into <see cref="WorldGeography"/> for city or wilderness loading.</summary>
    public void ApplyLocationToGeography(CityLocationInfo loc, ArenaAreaKind areaKind)
    {
        var geo = session.Geography;
        geo.Location.AreaKind = areaKind;
        geo.Location.ProvinceIndex = loc.Identity.ProvinceIndex;
        geo.Location.LocationId = loc.Identity.PackedLocationId;
        geo.Location.LocationKind = loc.Identity.LocationKind;

        if (!string.IsNullOrWhiteSpace(loc.Identity.LocationName))
            geo.Location.LocationName = loc.Identity.LocationName;

        if (areaKind == ArenaAreaKind.City)
            geo.Location.ActiveMifName = loc.Template.TemplateMifName;

        geo.Location.RegionQuadrant = loc.Coords.RegionQuadrant & 3;
        geo.Weather.ClimateCode = loc.Coords.ClimateCode;
        geo.Place.CitySeedWord = loc.Coords.CitySeedWord;
        geo.Place.LocationNameSeed = ((uint)(ushort)loc.Coords.WorldMapPosition.Y << 16)
            | (ushort)loc.Coords.WorldMapPosition.X;
        geo.Location.LocationSeed = loc.Coords.LocationSeed;
    }

    /// <summary>Selects the outdoor city or wilderness .INF descriptor filename from catalog tables.</summary>
    public string SelectOutdoorInfName(bool isWilderness, byte climateCode, byte activeWeatherCode) =>
        CityLocationRules.SelectOutdoorInfName(
            isWilderness,
            climateCode,
            activeWeatherCode,
            content.Catalog.Tables.Domains.LevelSim.WorldGen);

    /// <summary>Loads and parses an .INF descriptor by name from the active archive.</summary>
    public InfDescriptor? LoadInfDescriptor(string infName)
    {
        if (string.IsNullOrWhiteSpace(infName) || !content.Archive.TryReadAllBytes(infName, out var infBytes))
            return null;

        return InfDescriptor.Parse(infBytes, ResolveArchiveEntrySize);
    }

    private byte LookupCityClimate(int localX, int localY, CityDataTable? cityData, int provinceIndex)
    {
        var raw = GetTerrainImageRawBytes();

        if (raw == null || raw.Length == 0)
            return 0;

        return CityLocationRules.LookupCityClimate(
            localX,
            localY,
            cityData,
            provinceIndex,
            raw,
            content.Catalog.Tables.World.TerrainPaletteBytes);
    }

    private void ResolveCityDataRecord(
        CityDataTable? cityData,
        int resolvedProvince,
        int localIndex,
        bool isImperial,
        out string locName,
        out Vec2i localPos,
        out byte locFlags)
    {
        locName = session.Geography.Location.LocationName;
        var locX = 160;
        var locY = 100;
        locFlags = 0;

        if (cityData != null && (uint)resolvedProvince < (uint)cityData.Provinces.Count)
        {
            var prov = cityData.Provinces[resolvedProvince];

            if ((uint)localIndex < (uint)prov.Locations.Count)
            {
                var rec = prov.Locations[localIndex];

                if (!string.IsNullOrWhiteSpace(rec.Name))
                    locName = rec.Name;

                locX = rec.Position.X;
                locY = rec.Position.Y;
                locFlags = rec.Flags;
            }
        }

        if (string.IsNullOrWhiteSpace(locName))
            locName = isImperial ? "Imperial City" : session.Geography.GetProvinceName(resolvedProvince);

        localPos = new(locX, locY);
    }

    private CityDataTable? GetActiveCityData()
    {
        var table = session.ActiveCityData ?? session.Geography.CityData;

        if (table == null && content.IsLoaded)
        {
            session.Geography.LoadCityData();
            table = session.Geography.CityData;
        }

        return table;
    }

    private byte[]? GetTerrainImageRawBytes()
    {
        if (terrainImgCache != null)
            return terrainImgCache;

        if (content.IsLoaded && content.Archive.TryReadAllBytes("TERRAIN.IMG", out var raw))
            terrainImgCache = raw;

        return terrainImgCache;
    }

    private int ResolveArchiveEntrySize(string assetName) =>
        content.Archive.TryGetEntrySize(assetName, out var size) ? size : 0;
}
