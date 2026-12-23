namespace ArenaRE;

/// <summary>Pure CITYDATA location mutation, dungeon discovery, and tile-candidate helpers for Arena quests.</summary>
public static class QuestMapRules
{
    /// <summary>Computes travel days to packed location <paramref name="locationId"/> using classic 4-bit folding.</summary>
    public static ushort TravelDaysToPlace(
        CityDataTable? cityData,
        Vec2i currentWorldPos,
        byte locationId,
        int playerClassIndex,
        byte playerLevel)
    {
        if (cityData == null)
            return 1;

        var province = Math.Clamp(locationId >> 5, 0, cityData.Provinces.Count - 1);
        var entryIndex = locationId & 0x0F;
        var locations = cityData.Provinces[province].Locations;

        if ((uint)entryIndex >= (uint)locations.Count)
            return 1;

        var destPos = locations[entryIndex].Position;
        var travelDays = MainQuestCatalog.ComputeTravelDays(currentWorldPos, destPos, playerClassIndex, playerLevel);
        return (ushort)Math.Clamp(travelDays, 1, ushort.MaxValue);
    }

    /// <summary>Resolves the world coordinates of packed settlement <paramref name="locationId"/>.</summary>
    public static Vec2i ResolveLocationWorldPos(CityDataTable? cityData, int provinceIndex, byte locationId)
    {
        if (cityData == null || (uint)provinceIndex >= (uint)cityData.Provinces.Count)
            return default;

        var local = locationId & 0x1F;
        var locs = cityData.Provinces[provinceIndex].Locations;
        return (uint)local < (uint)locs.Count ? locs[local].Position : default;
    }

    /// <summary>Resolves the Main Quest contact town name for <paramref name="stage"/>.</summary>
    public static string ResolveMainQuestTownName(int stage, QuestCatalog tables)
    {
        if ((uint)stage < (uint)tables.Main.MainQuestTowns.Length && !string.IsNullOrEmpty(tables.Main.MainQuestTowns[stage]))
            return tables.Main.MainQuestTowns[stage];

        return (uint)stage < (uint)MainQuestCatalog.StaffStages.Count
            ? MainQuestCatalog.StaffStages[stage].TownName
            : string.Empty;
    }

    /// <summary>Resolves a display name for packed settlement <paramref name="locationId"/>.</summary>
    public static string ResolvePlaceDisplayName(CityDataTable? cityData, byte locationId)
    {
        var local = locationId & 0x1F;

        if (cityData == null)
            return $"Location {local}";

        var prov = locationId >> 5;
        return (uint)prov < (uint)cityData.Provinces.Count && (uint)local < (uint)cityData.Provinces[prov].Locations.Count
            ? cityData.Provinces[prov].Locations[local].Name
            : $"Location {local}";
    }

    /// <summary>Clears the wall plane voxel at the chest's packed square offset.</summary>
    public static ushort ClearQuestChestTile(ushort posX, ushort posY, Span<ushort> wallPlane)
    {
        var square = QuestTableRules.RecordSquare(posX, posY);
        var cellIndex = square >> 1;

        if ((uint)cellIndex < (uint)wallPlane.Length)
            wallPlane[cellIndex] = 0;

        return square;
    }

    /// <summary>Searches the 8 Moore-neighborhood squares around <paramref name="posXY"/> for an empty wall voxel.</summary>
    public static ushort? FindNearbyEmptySquare(ushort posXY, ReadOnlySpan<ushort> wallPlane, QuestCatalog tables)
    {
        var baseSquare = QuestTableRules.PackTileSquare((byte)(posXY & 0xFF), (byte)(posXY >> 8));
        var deltas = tables.Misc.NearbySquareDeltas;

        for (var i = 0; i < deltas.Length; i++)
        {
            var candidate = (ushort)(baseSquare + deltas[i]);
            var cellIdx = candidate >> 1;

            if ((uint)cellIdx < (uint)wallPlane.Length && wallPlane[cellIdx] == 0)
                return candidate;
        }

        return null;
    }

    /// <summary>Selects a usable candidate tile from a dungeon target coordinate list using a local RNG seed.</summary>
    public static QuestCandidateResult? PickQuestCandidate(
        uint seed,
        ReadOnlySpan<ushort> targetCoords,
        ReadOnlySpan<ushort> wallPlane,
        int mapWidth,
        int mapHeight)
    {
        var anyUsable = false;

        for (var i = 0; i < targetCoords.Length; i++)
        {
            if (IsCandidateUsable(targetCoords, wallPlane, mapWidth, mapHeight, i, out _, out _, out _))
            {
                anyUsable = true;
                break;
            }
        }

        if (!anyUsable)
            return null;

        var localRng = ArenaRng.FromSeed(seed);

        for (var guard = 0; guard < 4096; guard++)
        {
            var pick = localRng.Range(0, targetCoords.Length);

            if (IsCandidateUsable(targetCoords, wallPlane, mapWidth, mapHeight, pick, out var sq, out var tx, out var ty))
                return new((ushort)(pick << 1), sq, tx, ty);
        }

        return null;
    }

    /// <summary>Reveals a fixed dungeon entry (modes 2, 3, or 4) inside <paramref name="cityData"/>.</summary>
    public static DungeonRevealResult RevealDungeonEntry(
        CityDataTable cityData,
        int provinceIndex,
        int dungeonLocalIndex,
        bool markDiscovered,
        string? customName)
    {
        var provIdx = Math.Clamp(provinceIndex, 0, cityData.Provinces.Count - 1);
        var province = cityData.Provinces[provIdx];
        var maxLocal = QuestRules.FixedDungeonEntryCount + QuestRules.RandomDungeonEntryCount - 1;
        var clampedLocal = Math.Clamp(dungeonLocalIndex, 0, maxLocal);
        var absIndex = QuestRules.CityDataDungeonBaseIndex + clampedLocal;
        var current = absIndex < province.Locations.Count ? province.Locations[absIndex] : default;
        var updatedCityData = cityData;

        if (markDiscovered || !string.IsNullOrEmpty(customName))
        {
            var truncated = !string.IsNullOrEmpty(customName) && customName.Length > 19
                ? customName[..19]
                : customName;
            var newName = !string.IsNullOrEmpty(truncated) ? truncated : current.Name;
            var newFlags = markDiscovered ? (byte)(current.Flags | QuestRules.CityDataDiscoveredFlag) : current.Flags;
            updatedCityData = ReplaceCityLocation(cityData, provIdx, absIndex, current with { Name = newName, Flags = newFlags });
        }

        return new(provIdx, clampedLocal, absIndex, current.Position, updatedCityData);
    }

    /// <summary>Returns a copy of <paramref name="cityData"/> with the flags of a single location transformed.</summary>
    public static CityDataTable AdjustCityLocationFlags(
        CityDataTable cityData,
        int provinceIndex,
        int locationIndex,
        Func<byte, byte> transform)
    {
        if ((uint)provinceIndex >= (uint)cityData.Provinces.Count)
            return cityData;

        var prov = cityData.Provinces[provinceIndex];

        if ((uint)locationIndex >= (uint)prov.Locations.Count)
            return cityData;

        var loc = prov.Locations[locationIndex];
        return ReplaceCityLocation(cityData, provinceIndex, locationIndex, loc with { Flags = transform(loc.Flags) });
    }

    /// <summary>Returns a copy of <paramref name="cityData"/> with one location replaced.</summary>
    public static CityDataTable ReplaceCityLocation(
        CityDataTable cityData,
        int provinceIndex,
        int locationIndex,
        CityLocationRecord replacement)
    {
        var provinces = new List<ProvinceRecord>(cityData.Provinces.Count);

        for (var p = 0; p < cityData.Provinces.Count; p++)
        {
            var prov = cityData.Provinces[p];

            if (p != provinceIndex || (uint)locationIndex >= (uint)prov.Locations.Count)
            {
                provinces.Add(prov);
                continue;
            }

            var locs = new List<CityLocationRecord>(prov.Locations.Count);

            for (var i = 0; i < prov.Locations.Count; i++)
                locs.Add(i == locationIndex ? replacement : prov.Locations[i]);

            provinces.Add(prov with { Locations = locs });
        }

        return new(provinces);
    }

    private static bool IsCandidateUsable(
        ReadOnlySpan<ushort> targetCoords,
        ReadOnlySpan<ushort> wallPlane,
        int mapWidth,
        int mapHeight,
        int idx,
        out ushort square,
        out byte tx,
        out byte ty)
    {
        var coord = targetCoords[idx];
        tx = (byte)(coord & 0xFF);
        ty = (byte)(coord >> 8);
        square = 0;

        if (tx == 0 || ty == 0 || coord == 0xFFFF || tx >= mapWidth || ty >= mapHeight)
            return false;

        square = QuestTableRules.PackTileSquare(tx, ty);
        var cellIdx = square >> 1;
        return (uint)cellIdx < (uint)wallPlane.Length && wallPlane[cellIdx] == 0;
    }
}
