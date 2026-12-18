namespace ArenaRE;

/// <summary>Pure settlement template selection, coordinate conversion, TERRAIN.IMG climate lookup, and outdoor INF rules.</summary>
public static class CityLocationRules
{
    /// <summary>Packed location ID sentinel for the Imperial City (0x0100).</summary>
    public const int ImperialCityLocationId = 0x0100;
    /// <summary>Province index of the Imperial Province (8).</summary>
    public const int ImperialProvinceIndex = 8;

    private const ushort TerrainRowStride = 0x0140;

    /// <summary>Resolves the packed low location ID byte from province index and location ID.</summary>
    public static byte ResolveLocationIdLow(int provinceIndex, int locationId)
    {
        if (locationId is >= 0 and <= 0xFF && (locationId >> 5) == provinceIndex)
            return (byte)locationId;

        if (locationId is >= 0 and < 32 && provinceIndex is >= 0 and < ImperialProvinceIndex)
            return (byte)((provinceIndex << 5) | (locationId & 0x1F));

        return (byte)(locationId & 0xFF);
    }

    /// <summary>Selects the city MIF template family, walled status, settlement kind, variant, reserve list, and start tile.</summary>
    public static CityTemplateSelection SelectCityTemplate(int provinceIndex, int locationId, WorldTables tables)
    {
        var isImperial = provinceIndex == ImperialProvinceIndex || locationId == ImperialCityLocationId;

        if (isImperial)
            return new(true, true, WorldGeography.LocationKindCity, 6, 0, 0, tables.ImperialTemplateName, default);

        var locationIdLow = ResolveLocationIdLow(provinceIndex, locationId);
        var isPlain = IsPlainCityLocation(locationIdLow, tables.PlainCityTemplateIds);
        var isWalled = !isPlain;
        var localId = locationIdLow & 0x1F;

        int kind;
        int variantCount;
        int formatIndex;

        if (localId < 8)
        {
            kind = WorldGeography.LocationKindCity;
            variantCount = isPlain ? 3 : 5;
            formatIndex = isPlain ? 5 : 4;
        }
        else if (localId < 16)
        {
            kind = WorldGeography.LocationKindTown;
            variantCount = isPlain ? 2 : 5;
            formatIndex = isPlain ? 1 : 0;
        }
        else
        {
            kind = WorldGeography.LocationKindVillage;
            variantCount = isPlain ? 2 : 5;
            formatIndex = isPlain ? 3 : 2;
        }

        var variant = locationIdLow % variantCount;
        var reserveList = variant + (isWalled ? 0 : 5);
        var format = (uint)formatIndex < (uint)tables.CityTemplateFormats.Length
            ? tables.CityTemplateFormats[formatIndex]
            : string.Empty;
        var templateName = ArenaSprintfFormatter.FormatArenaSprintf(format, [variant + 1]);
        var starts = GetCityStartPositions(kind, isWalled, tables);
        var startTile = (uint)variant < (uint)starts.Length ? starts[variant] : new(4, 4);

        return new(false, isWalled, kind, 6 - kind, variant, reserveList, templateName, startTile);
    }

    /// <summary>Converts province-local CITYDATA coordinates into Tamriel world-map pixel coordinates (320x200).</summary>
    public static Vec2i CityLocalToGlobal(int localX, int localY, CityDataTable? cityData, int provinceIndex)
    {
        if (cityData == null || (uint)provinceIndex >= (uint)cityData.Provinces.Count)
            return new(Math.Clamp(localX, 0, 319), Math.Clamp(localY, 0, 199));

        var bounds = cityData.Provinces[provinceIndex].MapBounds;
        var provX = (ushort)bounds.Min.X;
        var provY = (ushort)bounds.Min.Y;
        var provW = (uint)Math.Max(0, bounds.Max.X - bounds.Min.X);
        var provH = (uint)Math.Max(0, bounds.Max.Y - bounds.Min.Y);

        var scaleX = (ushort)((provW * 100u) / 320u);
        var scaleY = (ushort)((provH * 100u) / 200u);
        var scaledX = (ushort)(((uint)(ushort)localX * scaleX) / 100u);
        var scaledY = (ushort)(((uint)(ushort)localY * scaleY) / 100u);

        return new((ushort)(scaledX + provX), (ushort)(scaledY + provY));
    }

    /// <summary>Computes the folded latitude map row from world-map Y coordinate.</summary>
    public static ushort ComputeMapRowFromWorldY(int worldY)
    {
        var shiftedY = (ushort)((ushort)worldY - 0x0064u);
        var negatedY = (ushort)(0u - shiftedY);
        return (ushort)((negatedY + 0x0200u) & 0x01FFu);
    }

    /// <summary>Computes the folded latitude map row for a province-local settlement coordinate.</summary>
    public static ushort ComputeCityMapRow(int localX, int localY, CityDataTable? cityData, int provinceIndex) =>
        ComputeMapRowFromWorldY(CityLocalToGlobal(localX, localY, cityData, provinceIndex).Y);

    /// <summary>Maps a raw TERRAIN.IMG palette pixel byte into climate index 0..6 (or 7 if unmatched).</summary>
    public static byte LookupTerrainIndex(byte pixelValue, ReadOnlySpan<byte> palette)
    {
        var limit = Math.Min(7, palette.Length);

        for (byte i = 0; i < limit; i++)
        {
            if (palette[i] == pixelValue)
                return i;
        }

        return 7;
    }

    /// <summary>Resolves the TERRAIN.IMG climate index (0..6), searching outward across water pixels (index 6).</summary>
    public static byte LookupCityClimate(
        int localX,
        int localY,
        CityDataTable? cityData,
        int provinceIndex,
        ReadOnlySpan<byte> terrainRaw,
        ReadOnlySpan<byte> palette)
    {
        if (terrainRaw.IsEmpty || palette.Length < 7)
            return 0;

        var globals = CityLocalToGlobal(localX, localY, cityData, provinceIndex);
        var pixelOffset = (ushort)((ushort)((ushort)globals.Y * TerrainRowStride) + (ushort)globals.X);
        var rawPixel = pixelOffset < terrainRaw.Length ? terrainRaw[pixelOffset] : (byte)0;
        var terrain = LookupTerrainIndex(rawPixel, palette);

        return terrain != 6 ? terrain : FindNearestLandClimate(terrainRaw, pixelOffset, palette);
    }

    /// <summary>Computes the outdoor climate band (0 = alpine, 4 = desert/swamp, 8 = temperate).</summary>
    public static int ComputeClimateBand(byte climateCode) =>
        climateCode is 1 or 4 ? 0 : climateCode is 3 or 5 ? 4 : 8;

    /// <summary>Selects the outdoor city or wilderness .INF descriptor filename from catalog tables.</summary>
    public static string SelectOutdoorInfName(
        bool isWilderness,
        byte climateCode,
        byte activeWeatherCode,
        WorldGenCatalog worldGen)
    {
        var climateBand = ComputeClimateBand(climateCode);

        if (isWilderness)
        {
            var entryIdx = Math.Clamp(3 * ((climateBand >> 2) & 0xFF) + (activeWeatherCode & 0x7F), 0, worldGen.WildInfNames.Length - 1);
            return worldGen.WildInfNames[entryIdx];
        }

        var weatherIdx = activeWeatherCode & 0x7F;

        if ((activeWeatherCode & 0x80) != 0 && weatherIdx == 1)
            weatherIdx = 3;

        var tableIdx = Math.Clamp(weatherIdx + climateBand, 0, worldGen.CityInfNames.Length - 1);
        return worldGen.CityInfNames[tableIdx];
    }

    /// <summary>Computes the 32-bit procedural city plan seed from local settlement map coordinates.</summary>
    public static uint ComputeCityPlanSeed(Vec2i localMapPos)
    {
        var seed = ((uint)(ushort)localMapPos.X << 16) | (ushort)localMapPos.Y;
        return seed == 0 ? 1u : seed;
    }

    /// <summary>Computes world-map coordinates, ruler seed word, and province-scaled location seed.</summary>
    public static CityLocationCoords ComputeLocationCoords(
        Vec2i localPos,
        byte locFlags,
        int resolvedProvince,
        byte climate,
        byte quadrant,
        CityDataTable? cityData)
    {
        var globals = CityLocalToGlobal(localPos.X, localPos.Y, cityData, resolvedProvince);
        var mapRow = ComputeMapRowFromWorldY(globals.Y);
        var shiftNibble = (ushort)(locFlags >> 4);
        var worldX = (ushort)globals.X;
        var worldY = (ushort)globals.Y;

        if (shiftNibble != 0)
        {
            var shiftBits = shiftNibble << 1;
            worldX = shiftBits >= 16 ? (ushort)0 : (ushort)(worldX << shiftBits);
            worldY = shiftBits >= 16 ? (ushort)0 : (ushort)(worldY << shiftBits);
        }

        var citySeedWord = (ushort)((worldX >> 8) | ((worldY & 0xFF) << 8));
        var scaledProvY = (ushort)((ushort)globals.Y * (ushort)resolvedProvince);
        var scaledProvXLow = (ushort)(((ushort)globals.X & 0xFFu) * (ushort)resolvedProvince);
        var locationSeed = ((uint)scaledProvXLow << 16) | scaledProvY;

        return new(localPos, new(worldX, worldY), mapRow, climate, quadrant, citySeedWord, locationSeed);
    }

    private static byte FindNearestLandClimate(ReadOnlySpan<byte> raw, ushort pixelOffset, ReadOnlySpan<byte> palette)
    {
        var waterByte = palette[6];
        ushort rowStep = TerrainRowStride;
        ushort colStep = 1;

        while (colStep != 0)
        {
            if (TrySampleNonWater(raw, (ushort)(pixelOffset + rowStep), waterByte, out var sample)
                || TrySampleNonWater(raw, (ushort)(pixelOffset + (ushort)(0u - rowStep)), waterByte, out sample)
                || TrySampleNonWater(raw, (ushort)(pixelOffset + colStep), waterByte, out sample)
                || TrySampleNonWater(raw, (ushort)(pixelOffset + (ushort)(0u - colStep)), waterByte, out sample))
            {
                return LookupTerrainIndex(sample, palette);
            }

            rowStep = (ushort)(rowStep + TerrainRowStride);
            colStep = (ushort)(colStep + 1u);
        }

        return 0;
    }

    private static bool TrySampleNonWater(ReadOnlySpan<byte> raw, ushort offset, byte waterByte, out byte sample)
    {
        sample = offset < raw.Length ? raw[offset] : (byte)0;
        return sample != waterByte;
    }

    private static bool IsPlainCityLocation(byte locationIdLow, ReadOnlySpan<byte> plainIds)
    {
        for (var i = 0; i < plainIds.Length; i++)
        {
            if (plainIds[i] == locationIdLow)
                return true;
        }

        return false;
    }

    private static Vec2i[] GetCityStartPositions(int locationKind, bool isWalled, WorldTables world) => locationKind switch
    {
        WorldGeography.LocationKindCity => isWalled ? world.CityWalledStartPositions : world.CityPlainStartPositions,
        WorldGeography.LocationKindTown => isWalled ? world.TownWalledStartPositions : world.TownPlainStartPositions,
        _ => isWalled ? world.VillageWalledStartPositions : world.VillagePlainStartPositions,
    };
}
