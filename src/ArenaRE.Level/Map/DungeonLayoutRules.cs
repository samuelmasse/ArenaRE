namespace ArenaRE;

/// <summary>Pure multi-floor procedural dungeon layout planning, floor count rolling, and stair cell pairing.</summary>
public static class DungeonLayoutRules
{
    /// <summary>Maximum valid dungeon floor count (0x4000).</summary>
    public const ushort MaxDungeonLevels = 0x4000;

    /// <summary>Rolls dungeon floor count (4 when matching a quest slot, else 1..2), always advancing <paramref name="rng"/>.</summary>
    public static ushort RollDungeonLevelCount(
        ArenaRng rng,
        byte locProvince,
        byte locId,
        byte quest1Province,
        byte quest1Local,
        byte quest2Province,
        byte quest2Local)
    {
        var rolled = rng.Range(1, 3);
        var locLocal = (byte)(locId & 0x1Fu);

        if (locProvince == quest1Province && locLocal == quest1Local)
            return 4;

        if (locProvince == quest2Province && locLocal == quest2Local)
            return 4;

        return rolled;
    }

    /// <summary>Rolls a stair cell byte offset inside a (<paramref name="widthChunks"/> x <paramref name="heightChunks"/>) grid.</summary>
    public static bool TryPickStairCell(ArenaRng rng, ushort widthChunks, ushort heightChunks, out ushort stairCell)
    {
        var firstRoll = rng.Next();

        if (heightChunks == 0)
        {
            stairCell = 0;
            return false;
        }

        var rowRem = (ushort)(firstRoll % heightChunks);
        var rowPart = (ushort)((rowRem & 0xFF00u) | (byte)((rowRem & 0xFFu) << 3));

        var secondRoll = rng.Next();

        if (widthChunks == 0)
        {
            stairCell = 0;
            return false;
        }

        var colRem = (ushort)(secondRoll % widthChunks);
        var colPart = (ushort)((colRem & 0xFF00u) | (byte)((colRem & 0xFFu) << 1));
        stairCell = (ushort)(rowPart + colPart);
        return true;
    }

    /// <summary>Plans a multi-floor dungeon layout with non-repeating vertically aligned stair pairs.</summary>
    public static bool TrySetupDungeonLayout(
        ArenaRng rng,
        ushort widthMinus1,
        ushort heightMinus1,
        ushort levelCount,
        ref ushort mapFlags,
        ref ushort levelFlags,
        out DungeonLayoutPlan layout)
    {
        layout = default;

        if (levelCount == 0 || levelCount > MaxDungeonLevels)
            return false;

        var chunksW = (ushort)(widthMinus1 + 1u);
        var chunksH = (ushort)(heightMinus1 + 1u);

        if ((ushort)(chunksW + chunksH) == 2u)
            chunksW = (ushort)(chunksW + 1u);

        mapFlags = (ushort)(mapFlags & DungeonLocationRules.MapFlagDungeonClearMask);
        levelFlags = (ushort)(levelFlags | DungeonLocationRules.LevelFlagDungeon);

        var dungeonSeed = rng.Seed;
        var widthTiles = (ushort)(chunksW << 5);
        var heightTiles = (ushort)(chunksH << 5);
        var effW = (ushort)(widthTiles >> 5);
        var effH = (ushort)(heightTiles >> 5);

        if (!TryRollStairCellPairs(rng, effW, effH, levelCount, out var stairCells))
            return false;

        layout = new(dungeonSeed, widthTiles, heightTiles, levelCount, stairCells, rng.Seed);
        return true;
    }

    /// <summary>Derives effective dungeon seed, rolls floor count, and creates the 2x1 or 2x2 layout plan.</summary>
    public static bool TryEnterDungeon(
        uint locationSeed,
        ushort wildOriginX,
        ushort wildOriginY,
        ref ushort gameFlags,
        ref ushort levelFlags,
        byte locProvince,
        byte locId,
        byte quest1Province,
        byte quest1Local,
        byte quest2Province,
        byte quest2Local,
        out DungeonLayoutPlan layout,
        out uint effectiveSeed)
    {
        var seed = locationSeed;

        if ((gameFlags & DungeonLocationRules.GameFlagWildSeed) != 0)
        {
            seed = DungeonLocationRules.ComputeWildDungeonSeed(seed, wildOriginX, wildOriginY);
            gameFlags = (ushort)(gameFlags | DungeonLocationRules.GameFlagLargeGrid);
        }

        effectiveSeed = seed;
        var rng = ArenaRng.FromSeed(seed);
        levelFlags = (ushort)(levelFlags & ~DungeonLocationRules.LevelFlagKeepPos);

        var levels = RollDungeonLevelCount(rng, locProvince, locId, quest1Province, quest1Local, quest2Province, quest2Local);
        var heightMinus1 = (ushort)((gameFlags & DungeonLocationRules.GameFlagLargeGrid) != 0 ? 1 : 0);
        ushort mapFlags = 0;
        return TrySetupDungeonLayout(rng, 1, heightMinus1, levels, ref mapFlags, ref levelFlags, out layout);
    }

    /// <summary>Deterministically generates one complete procedural dungeon floor from archive templates.</summary>
    public static bool TryGenerateDungeonFloor(
        ArenaArchive archive,
        DungeonAssetCatalog dungeonAssets,
        uint locationSeed,
        ushort wildOriginX,
        ushort wildOriginY,
        ushort gameFlags,
        byte provinceIndex,
        byte locationId,
        int floorIndex,
        byte quest1Province,
        byte quest1Local,
        byte quest2Province,
        byte quest2Local,
        out DungeonFloorResult result,
        out InfDescriptor? inf)
    {
        result = default;
        inf = null;

        var workingFlags = gameFlags;
        var levelFlags = (ushort)0;

        if (!TryEnterDungeon(
            locationSeed,
            wildOriginX,
            wildOriginY,
            ref workingFlags,
            ref levelFlags,
            provinceIndex,
            locationId,
            quest1Province,
            quest1Local,
            quest2Province,
            quest2Local,
            out var layout,
            out _))
        {
            return false;
        }

        return TryGenerateDungeonFloorFromLayout(archive, dungeonAssets, layout, floorIndex, out result, out inf);
    }

    /// <summary>Generates one procedural dungeon floor from an existing <paramref name="layout"/>.</summary>
    public static bool TryGenerateDungeonFloorFromLayout(
        ArenaArchive archive,
        DungeonAssetCatalog dungeonAssets,
        DungeonLayoutPlan layout,
        int floorIndex,
        out DungeonFloorResult result,
        out InfDescriptor? inf)
    {
        result = default;
        inf = null;

        if (!archive.TryReadAllBytes(DungeonLocationRules.GetRandomMifFileName(dungeonAssets), out var randomBytes))
            return false;

        var randomMif = MifMap.Parse(randomBytes);

        if (randomMif.Levels.Count == 0)
            return false;

        MifMap? blankMif = null;

        if (archive.TryReadAllBytes(DungeonLocationRules.GetBlankMifFileName(dungeonAssets), out var blankBytes))
            blankMif = MifMap.Parse(blankBytes);

        if (archive.TryReadAllBytes(DungeonLocationRules.GetDungeonInfoFileName(dungeonAssets), out var infBytes))
            inf = InfDescriptor.Parse(infBytes, name => archive.TryGetEntrySize(name, out var s) ? s : -1);

        var clampedFloor = Math.Clamp(floorIndex, 0, Math.Max(0, layout.LevelCount - 1));
        return DungeonChunkStitcher.TryRunDungeonLevelHook(
            layout,
            (byte)clampedFloor,
            randomMif,
            blankMif,
            inf,
            dungeonAssets,
            out result);
    }

    private static bool TryRollStairCellPairs(
        ArenaRng rng,
        ushort effW,
        ushort effH,
        ushort levelCount,
        out byte[] stairCells)
    {
        stairCells = new byte[levelCount * 2];

        if (!TryPickStairCell(rng, effW, effH, out var firstCell))
            return false;

        var cursor = 0;
        stairCells[cursor++] = (byte)firstCell;

        for (var remaining = (int)levelCount; remaining > 0; remaining--)
        {
            var prevCell = stairCells[cursor - 1];

            if (!TryRollDistinctStairCell(rng, effW, effH, prevCell, out var nextCell))
                return false;

            stairCells[cursor++] = nextCell;

            if (remaining == 1)
                break;

            stairCells[cursor++] = nextCell;
        }

        return true;
    }

    private static bool TryRollDistinctStairCell(
        ArenaRng rng,
        ushort effW,
        ushort effH,
        byte prevCell,
        out byte nextCell)
    {
        nextCell = 0;
        var tortoise = rng.Seed;
        var power = 1u;
        var steps = 0u;

        while (true)
        {
            if (!TryPickStairCell(rng, effW, effH, out var rolled))
                return false;

            nextCell = (byte)rolled;

            if (nextCell != prevCell)
                return true;

            steps++;

            if (rng.Seed == tortoise)
                return false;

            if (steps == power)
            {
                tortoise = rng.Seed;
                power <<= 1;
                steps = 0;
            }
        }
    }
}
