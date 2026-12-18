namespace ArenaRE;

/// <summary>Pure procedural city plan reservation, block selection, wall postprocessing, and base plane copy rules.</summary>
public static class CityPlanRules
{
    /// <summary>Maximum number of 20x20 block cells in a procedural city plan (6x6 = 36).</summary>
    public const int CityPlanCells = 36;
    /// <summary>Tile dimension of one procedural city block (20x20).</summary>
    public const int CityBlockDim = 20;

    private const int RerollSafetyLimit = 1 << 20;

    /// <summary>Clears the city plan and marks reserved cells from the selected reserve list.</summary>
    public static void ReserveCityBlocks(Span<byte> plan, int reserveListIndex, WorldTables tables)
    {
        var clearLen = Math.Min(CityPlanCells, plan.Length);
        plan[..clearLen].Clear();

        var lists = tables.ReservedCityBlockLists;

        if ((uint)reserveListIndex >= (uint)lists.Length)
            return;

        var list = lists[reserveListIndex];

        for (var i = 0; i < list.Length; i++)
        {
            var cellIdx = list[i];

            if (cellIdx == 0)
                break;

            if (cellIdx < plan.Length)
                plan[cellIdx] = (byte)(plan[cellIdx] + 1);
        }
    }

    /// <summary>Populates empty city plan cells with required block types and weighted random fill blocks.</summary>
    public static bool PopulatePlanCells(
        Span<byte> plan,
        int cellCount,
        ReadOnlySpan<CityBlockFillEntry> fillTable,
        ArenaRng rng)
    {
        for (byte blockType = 0; blockType < 6; blockType++)
        {
            if (!PlaceCityBlockIn(plan, cellCount, blockType, rng))
                return false;
        }

        if (fillTable.IsEmpty)
            return false;

        var zeroCount = 0;

        for (var idx = 0; idx < cellCount; idx++)
        {
            if (plan[idx] == 0)
                zeroCount++;
        }

        for (var iter = 0; iter < zeroCount; iter++)
        {
            var roll = rng.Next();
            var blockType = fillTable[^1].BlockType;

            for (var t = 0; t < fillTable.Length; t++)
            {
                if (roll <= fillTable[t].Threshold)
                {
                    blockType = fillTable[t].BlockType;
                    break;
                }
            }

            if (!PlaceCityBlockIn(plan, cellCount, blockType, rng))
                return false;
        }

        return true;
    }

    /// <summary>Selects a procedural city block MIF filename (rolling rotation before variation index).</summary>
    public static string? SelectCityBlockName(byte cell, WorldTables tables, ArenaRng rng)
    {
        if (cell < 2)
            return null;

        var codeIdx = cell - 2;
        var codes = tables.CityBlockCodes;
        var varCounts = tables.CityBlockVariationCounts;

        if ((uint)codeIdx >= (uint)codes.Length || (uint)codeIdx >= (uint)varCounts.Length)
            return null;

        var rotRoll = rng.Next();
        var rotChar = (char)('a' + (rotRoll & 3));
        var varRoll = rng.Next();
        var varCount = varCounts[codeIdx];

        if (varCount == 0)
            return null;

        var variation = (ushort)(varRoll % varCount);
        var code = codes[codeIdx];

        if (variation > 9)
        {
            var tens = (char)('0' + ((variation / 10) & 0xFF));
            var ones = (char)('0' + (variation % 10));
            return $"{code}bd{tens}{ones}{rotChar}.mif";
        }

        var shortDigit = (char)('0' + (variation % 10));

        if (shortDigit == '0')
            shortDigit = '1';

        return $"{code}bd{shortDigit}{rotChar}.mif";
    }

    /// <summary>Transforms base city template border palace arches (0x9x34/0x9x35) into oriented edge barriers.</summary>
    public static void PostprocessCityWallPlane(ushort[] walls, int mapWidth, int mapHeight)
    {
        var widthU16 = (ushort)Math.Max(1, mapWidth);
        var heightU16 = (ushort)Math.Max(1, mapHeight);
        var rowBytes = (ushort)(widthU16 + widthU16);
        var lastRowOff = (ushort)((ushort)(rowBytes * heightU16) - rowBytes);
        ushort cursor = 0;

        for (var wordIdx = 0; wordIdx < LevelVoxelGrid.GridCells; wordIdx++)
        {
            var tileWord = walls[wordIdx];
            var nextOff = (ushort)(cursor + 2u);

            if ((short)tileWord < 0 && (tileWord >> 12) == 9 && (tileWord & 0xFF) is 0x34 or 0x35)
                walls[wordIdx] = ComputeBorderArchWord(tileWord, cursor, nextOff, widthU16, rowBytes, lastRowOff);

            cursor = nextOff;
        }
    }

    /// <summary>Copies a row-major MIF plane slice into the top-left of a 128x128 voxel grid plane.</summary>
    public static void CopyBasePlane(ushort[] src, ushort[] dst, Vec2i size)
    {
        if (src.Length == 0)
            return;

        var maxY = Math.Min(size.Y, LevelVoxelGrid.GridDim);
        var maxX = Math.Min(size.X, LevelVoxelGrid.GridDim);

        for (var y = 0; y < maxY; y++)
        {
            var off = y * size.X;

            if (off + maxX > src.Length)
                break;

            src.AsSpan(off, maxX).CopyTo(dst.AsSpan(y << 7, maxX));
        }
    }

    private static ushort ComputeBorderArchWord(
        ushort tileWord,
        ushort cursor,
        ushort nextOff,
        ushort widthU16,
        ushort rowBytes,
        ushort lastRowOff)
    {
        var baseTile = (ushort)((tileWord & 0x003F) | 0xA500);

        if (nextOff <= rowBytes)
            return (ushort)((baseTile ^ 1) | 0x0080);

        if (nextOff >= lastRowOff)
            return baseTile;

        if (cursor % widthU16 == 0)
            return (ushort)(baseTile | 0x0040);

        var flipped = (baseTile & 0x003F) == 0x0033 ? baseTile : (ushort)(baseTile ^ 1);
        return (ushort)(flipped | 0x00C0);
    }

    private static bool PlaceCityBlockIn(Span<byte> plan, int cellCount, byte blockType, ArenaRng rng)
    {
        if (cellCount <= 0)
        {
            rng.Next();
            return false;
        }

        if (!HasEmptyPlanCell(plan, cellCount))
            return false;

        var savedSeed = rng.Seed;
        var power = 1u;
        var steps = 0u;

        for (var attempt = 0; attempt < RerollSafetyLimit; attempt++)
        {
            var slot = rng.Next() % cellCount;

            if ((sbyte)plan[slot] < 1)
            {
                plan[slot] = (byte)(blockType + 2);
                return true;
            }

            steps++;

            if (rng.Seed == savedSeed)
                break;

            if (steps == power)
            {
                savedSeed = rng.Seed;
                power <<= 1;
                steps = 0;
            }
        }

        return false;
    }

    private static bool HasEmptyPlanCell(ReadOnlySpan<byte> plan, int cellCount)
    {
        for (var i = 0; i < cellCount; i++)
        {
            if ((sbyte)plan[i] < 1)
                return true;
        }

        return false;
    }
}
