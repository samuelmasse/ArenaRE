namespace ArenaRE;

/// <summary>Resolves current and remote target <see cref="CityBuildingDirectory"/> tables for city quest generation.</summary>
[World]
public class WorldCityQuestDirectory(
    AppArenaContent content,
    WorldSession session,
    WorldCityQuestPlanSampler planSampler)
{
    private const int RerollSafetyLimit = 1 << 20;

    /// <summary>Builds a <see cref="CityBuildingDirectory"/> with Mages Guild and Palace doorway squares mapped to classic slots.</summary>
    public CityBuildingDirectory ResolveCityBuildingDirectory()
    {
        var geography = session.Geography;
        var dir = geography.BuildCityBuildingDirectory();
        var buildings = geography.CityBuildings;
        ushort guildSquare = 0;
        ushort palaceSquare = 0;

        for (var i = 0; i < buildings.Count; i++)
        {
            var b = buildings[i];
            var tileSquare = (ushort)(((b.Tile.Y & 0xFF) << 8) | (b.Tile.X & 0xFF));
            var square = b.PlaceSeed.EncodedSquare != 0 ? b.PlaceSeed.EncodedSquare : tileSquare;

            if (b.BuildingKind == WorldGeography.BuildingKindMagesGuild && guildSquare == 0)
                guildSquare = square;
            else if (b.BuildingKind == WorldGeography.BuildingKindPalace && palaceSquare == 0)
                palaceSquare = square;
        }

        var fallbackGuild = palaceSquare == 0 ? dir.PalaceSquare : (ushort)0;
        var resolvedGuild = guildSquare != 0 ? guildSquare : fallbackGuild;
        var resolvedPalace = palaceSquare != 0 ? palaceSquare : dir.SpecialSquare;
        return new(dir.Taverns, dir.Temples, dir.Stores, resolvedGuild, resolvedPalace);
    }

    /// <summary>Builds a simulated target <see cref="CityBuildingDirectory"/> for a remote Palace quest destination.</summary>
    public CityBuildingDirectory BuildTargetCityBuildingDirectory(
        CityBuildingDirectory currentDir,
        byte targetLocationId)
    {
        if (!TryGetTargetLocalPosition(targetLocationId, out var localPos))
            return currentDir;

        var planSeed = ((uint)(ushort)localPos.X << 16) | (ushort)localPos.Y;
        var (headerTaverns, headerStores, headerTemples, infoEndSeed) =
            planSampler.SampleTargetHeaderCounts(targetLocationId, planSeed);
        var taverns = RollBuildingEntries(
            Math.Min(headerTaverns, currentDir.Taverns.Count),
            currentDir.Taverns, 0x17, 0x17, false, infoEndSeed);
        var stores = RollBuildingEntries(
            Math.Min(headerStores, currentDir.Stores.Count),
            currentDir.Stores, 0x14, 0x0A, false, planSeed);
        var temples = RollBuildingEntries(
            Math.Min(headerTemples, currentDir.Temples.Count),
            currentDir.Temples, 3, 2, true, planSeed);
        ApplyFixedTargetTemplePair(temples, targetLocationId);
        return new(taverns, temples, stores, currentDir.PalaceSquare, currentDir.SpecialSquare);
    }

    private bool TryGetTargetLocalPosition(byte targetLocationId, out Vec2i localPos)
    {
        localPos = default;

        if (targetLocationId == (byte)(session.Geography.Location.LocationId & 0xFF))
            return false;

        var cityData = session.ActiveCityData;
        var targetProv = targetLocationId >> 5;
        var targetLocal = targetLocationId & 0x1F;

        if (!content.IsLoaded || cityData == null || (uint)targetProv >= (uint)cityData.Provinces.Count)
            return false;

        var locations = cityData.Provinces[targetProv].Locations;

        if ((uint)targetLocal >= (uint)locations.Count)
            return false;

        localPos = locations[targetLocal].Position;
        return true;
    }

    private static void ApplyFixedTargetTemplePair(List<uint> temples, byte targetLocationId)
    {
        if (temples.Count == 0 || targetLocationId is not (0x02 or 0xE0))
            return;

        var fixedPair = targetLocationId == 0x02 ? 0x0701u : 0x0802u;
        temples[0] = (temples[0] & 0xFFFFu) | (fixedPair << 16);
    }

    private static List<uint> RollBuildingEntries(
        int count,
        IReadOnlyList<uint> squareSource,
        byte die1,
        byte die2,
        bool isTemple,
        uint initialSeed)
    {
        List<uint> result = [];
        var activeDie2 = die2;
        var seed = initialSeed;

        for (var i = 0; i < count; i++)
        {
            if (die1 == 0 || (result.Count > 0 && AreBuildingPairsExhausted(result, die1, activeDie2, isTemple)))
                break;

            if (!TryRollUniqueBuildingPair(result, die1, ref activeDie2, isTemple, ref seed, out var first, out var second))
                break;

            var square = i < squareSource.Count ? squareSource[i] & 0xFFFFu : 0u;
            result.Add(square | ((uint)first << 16) | ((uint)second << 24));
        }

        return result;
    }

    private static bool TryRollUniqueBuildingPair(
        List<uint> existing,
        byte die1,
        ref byte activeDie2,
        bool isTemple,
        ref uint seed,
        out byte first,
        out byte second)
    {
        first = 0;
        second = 0;

        for (var rerolls = 0; rerolls <= RerollSafetyLimit; rerolls++)
        {
            first = RollZeroTo(ref seed, die1);

            if (isTemple)
                activeDie2 = first == 0 ? (byte)5 : first == 1 ? (byte)9 : first == 2 ? (byte)10 : activeDie2;

            second = RollZeroTo(ref seed, activeDie2);

            if (!ContainsBuildingPair(existing, first, second))
                return true;
        }

        return false;
    }

    private static byte RollZeroTo(ref uint seed, byte maxExclusive)
    {
        if (maxExclusive == 0)
            return 0;

        seed = (uint)((ulong)seed * ArenaRng.Multiplier);
        return (byte)((ushort)(seed >> 16) % maxExclusive);
    }

    private static bool AreBuildingPairsExhausted(List<uint> entries, byte die1, byte curDie2, bool isTemple)
    {
        for (var first = 0; first < die1; first++)
        {
            var bound = !isTemple ? curDie2 : first == 0 ? 5 : first == 1 ? 9 : first == 2 ? 10 : curDie2;

            for (var second = 0; second < bound; second++)
            {
                if (!ContainsBuildingPair(entries, (byte)first, (byte)second))
                    return false;
            }
        }

        return true;
    }

    private static bool ContainsBuildingPair(List<uint> entries, byte first, byte second)
    {
        var packed = (ushort)(((ushort)second << 8) | first);

        for (var i = 0; i < entries.Count; i++)
        {
            if ((ushort)(entries[i] >> 16) == packed)
                return true;
        }

        return false;
    }
}
