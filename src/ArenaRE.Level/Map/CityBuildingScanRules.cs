namespace ArenaRE;

/// <summary>Pure city building doorway scanning, unique name pair rolling, and shop stat rules.</summary>
public static class CityBuildingScanRules
{
    private const int RerollSafetyLimit = 1 << 20;

    /// <summary>Scans <paramref name="walls"/> for matching building doorway tiles and rolls unique name index pairs.</summary>
    public static List<ScannedCityBuilding> ScanCityBuildings(
        ushort[] walls,
        ushort targetWord,
        byte die1,
        byte die2,
        bool isTemple,
        ArenaRng rng)
    {
        var result = new List<ScannedCityBuilding>();
        var activeDie2 = die2;

        for (var wordIdx = 0; wordIdx < LevelVoxelGrid.GridCells; wordIdx++)
        {
            if (walls[wordIdx] != targetWord)
                continue;

            var tileX = wordIdx & 0x7F;
            var tileY = wordIdx >> 7;
            var encodedSquare = (ushort)((tileY << 8) | tileX);

            if (die1 == 0 || (result.Count > 0 && AreBuildingPairsExhausted(result, die1, activeDie2, isTemple)))
                break;

            if (!TryRollUniqueBuildingPair(result, die1, ref activeDie2, isTemple, rng, out var first, out var second))
                break;

            result.Add(new(encodedSquare, new(tileX, tileY), first, second));
        }

        return result;
    }

    /// <summary>Rolls shop level, quality, and price factor from catalog step/range tables.</summary>
    public static (int ShopLevel, int ShopQuality, int PriceFactor) RollShopStats(
        int buildingKind,
        int locationKind,
        uint seed,
        ShopTables shopTables)
    {
        var rng = ArenaRng.FromSeed(seed);
        var bandRoll = (byte)rng.Range(0, 0x65);
        var steps = shopTables.ShopLevelSteps;
        var band = 0;

        while (band < steps.Length - 1 && bandRoll > steps[band])
            band++;

        var ranges = locationKind == WorldGeography.LocationKindCity
            ? shopTables.ShopLevelRangesCity0
            : locationKind == WorldGeography.LocationKindTown
                ? shopTables.ShopLevelRangesCity1
                : shopTables.ShopLevelRangesOther;

        var pairIdx = Math.Clamp(band * 2, 0, Math.Max(0, ranges.Length - 2));
        var shopLevel = (byte)rng.Range(ranges[pairIdx], ranges[pairIdx + 1]);
        var (factorLo, factorHi, qualityLo, qualityHi) = GetShopRollBounds(buildingKind);
        var factorRoll = rng.Range(factorLo, factorHi);
        var qualityRoll = rng.Range(qualityLo, qualityHi);
        return (shopLevel, (byte)(qualityRoll + shopLevel), (byte)(shopLevel + factorRoll));
    }

    /// <summary>Finds all tile coordinates in <paramref name="walls"/> equal to <paramref name="targetWord"/>.</summary>
    public static List<Vec2i> FindMatchingWallTiles(ushort[] walls, ushort targetWord)
    {
        var tiles = new List<Vec2i>();

        for (var idx = 0; idx < LevelVoxelGrid.GridCells; idx++)
        {
            if (walls[idx] == targetWord)
                tiles.Add(new(idx & 0x7F, idx >> 7));
        }

        return tiles;
    }

    /// <summary>Locates the palace entrance tile, checking solid menu doors first and postprocessed arches second.</summary>
    public static Vec2i? FindPalaceTile(ushort[] walls, int[] menuIds)
    {
        ReadOnlySpan<int> palaceMenus = [11, 12, 13];

        for (var m = 0; m < palaceMenus.Length; m++)
        {
            if (!TryGetMenuWallWord(menuIds, palaceMenus[m], out var targetWord))
                continue;

            for (var idx = 0; idx < LevelVoxelGrid.GridCells; idx++)
            {
                if (walls[idx] == targetWord)
                    return new(idx & 0x7F, idx >> 7);
            }
        }

        for (var m = 0; m < palaceMenus.Length; m++)
        {
            var slot = palaceMenus[m];

            if ((uint)slot >= (uint)menuIds.Length || menuIds[slot] < 0)
                continue;

            var texId = menuIds[slot] & 0x3F;

            for (var idx = 0; idx < LevelVoxelGrid.GridCells; idx++)
            {
                var w = walls[idx];

                if ((w & 0xF000) == 0xA000 && (w & 0x003F) == texId)
                    return new(idx & 0x7F, idx >> 7);
            }
        }

        return null;
    }

    /// <summary>Reads the repeated wall texture word for <paramref name="menuSlot"/> from <paramref name="menuIds"/>.</summary>
    public static bool TryGetMenuWallWord(int[] menuIds, int menuSlot, out ushort targetWord)
    {
        if ((uint)menuSlot < (uint)menuIds.Length && menuIds[menuSlot] >= 0)
        {
            var texByte = (byte)(menuIds[menuSlot] & 0xFF);
            targetWord = (ushort)((texByte << 8) | texByte);
            return true;
        }

        targetWord = 0;
        return false;
    }

    private static bool TryRollUniqueBuildingPair(
        List<ScannedCityBuilding> existing,
        byte die1,
        ref byte activeDie2,
        bool isTemple,
        ArenaRng rng,
        out byte first,
        out byte second)
    {
        first = 0;
        second = 0;

        for (var rerolls = 0; rerolls <= RerollSafetyLimit; rerolls++)
        {
            first = (byte)(rng.Range(0, die1) & 0xFF);

            if (isTemple)
                activeDie2 = first == 0 ? (byte)5 : first == 1 ? (byte)9 : first == 2 ? (byte)10 : activeDie2;

            second = (byte)(rng.Range(0, activeDie2) & 0xFF);

            if (!ContainsBuildingPair(existing, first, second))
                return true;
        }

        return false;
    }

    private static bool AreBuildingPairsExhausted(List<ScannedCityBuilding> entries, byte die1, byte curDie2, bool isTemple)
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

    private static bool ContainsBuildingPair(List<ScannedCityBuilding> entries, byte first, byte second)
    {
        for (var i = 0; i < entries.Count; i++)
        {
            if (entries[i].First == first && entries[i].Second == second)
                return true;
        }

        return false;
    }

    private static (int FactorLo, int FactorHi, int QualityLo, int QualityHi) GetShopRollBounds(int buildingKind) => buildingKind switch
    {
        WorldGeography.BuildingKindTavern => (1, 0x65, 0x28, 0x3D),
        WorldGeography.BuildingKindEquipmentStore => (1, 0x65, 0x1E, 0x47),
        _ => (0x32, 0x65, 0x28, 0x51),
    };
}
