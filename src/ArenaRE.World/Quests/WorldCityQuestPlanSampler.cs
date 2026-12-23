namespace ArenaRE;

/// <summary>Simulates target settlement procedural city block plans to count taverns, stores, and temples.</summary>
[World]
public class WorldCityQuestPlanSampler(AppArenaContent content)
{
    private const int CityPlanCells = 36;
    private const int BlockHeaderOffset = 6;
    private const int RerollSafetyLimit = 1 << 20;

    /// <summary>Simulates the city block plan for <paramref name="targetLocationId"/> and returns header counts and end seed.</summary>
    public (int Taverns, int Stores, int Temples, uint FinalSeed) SampleTargetHeaderCounts(
        byte targetLocationId,
        uint planSeed)
    {
        var worldTables = content.Catalog.Tables.World;
        ResolveTargetCityPlanSpec(targetLocationId, worldTables.PlainCityTemplateIds, out var dim, out var reserveList);
        var seed = planSeed;
        Span<byte> plan = stackalloc byte[CityPlanCells];
        ReserveCityBlocks(plan, reserveList, worldTables);
        var cellCount = dim * dim;

        for (var i = 0; i < cellCount; i++)
        {
            if (plan[i] != 1)
                plan[i] = 0;
        }

        if (!PopulatePlanCells(plan, cellCount, worldTables.CityBlockFillTable, ref seed))
            return (0, 0, 0, seed);

        var headerTaverns = 0;
        var headerStores = 0;
        var headerTemples = 0;

        for (var i = 0; i < cellCount; i++)
        {
            var blockName = SelectCityBlockName(plan[i], worldTables, ref seed);

            if (blockName == null || !content.Archive.TryReadAllBytes(blockName, out var bytes))
                continue;

            if (bytes.Length < BlockHeaderOffset + 0x21)
                continue;

            headerTaverns += BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(BlockHeaderOffset + 0x1B, 2));
            headerStores += BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(BlockHeaderOffset + 0x1D, 2));
            headerTemples += BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(BlockHeaderOffset + 0x1F, 2));
        }

        return (headerTaverns, headerStores, headerTemples, seed);
    }

    private static void ResolveTargetCityPlanSpec(
        byte locationIdLow,
        ReadOnlySpan<byte> plainIds,
        out int gridDim,
        out int reserveListIndex)
    {
        var isPlain = false;

        for (var i = 0; i < plainIds.Length; i++)
        {
            if (plainIds[i] == locationIdLow)
            {
                isPlain = true;
                break;
            }
        }

        var localId = locationIdLow & 0x1F;
        int kind;
        int variantCount;

        if (localId < 8)
        {
            kind = WorldGeography.LocationKindCity;
            variantCount = isPlain ? 3 : 5;
        }
        else if (localId < 16)
        {
            kind = WorldGeography.LocationKindTown;
            variantCount = isPlain ? 2 : 5;
        }
        else
        {
            kind = WorldGeography.LocationKindVillage;
            variantCount = isPlain ? 2 : 5;
        }

        var variant = locationIdLow % variantCount;
        reserveListIndex = variant + (isPlain ? 5 : 0);
        gridDim = 6 - kind;
    }

    private static void ReserveCityBlocks(Span<byte> plan, int reserveListIndex, WorldTables tables)
    {
        plan.Clear();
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

    private static bool PopulatePlanCells(
        Span<byte> plan,
        int cellCount,
        ReadOnlySpan<CityBlockFillEntry> fillTable,
        ref uint seed)
    {
        for (byte blockType = 0; blockType < 6; blockType++)
        {
            if (!PlaceCityBlockIn(plan, cellCount, blockType, ref seed))
                return false;
        }

        if (fillTable.IsEmpty)
            return false;

        var zeroCount = 0;

        for (var i = 0; i < cellCount; i++)
        {
            if (plan[i] == 0)
                zeroCount++;
        }

        for (var iter = 0; iter < zeroCount; iter++)
        {
            var roll = NextRoll(ref seed);
            var blockType = fillTable[^1].BlockType;

            for (var t = 0; t < fillTable.Length; t++)
            {
                if (roll <= fillTable[t].Threshold)
                {
                    blockType = fillTable[t].BlockType;
                    break;
                }
            }

            if (!PlaceCityBlockIn(plan, cellCount, blockType, ref seed))
                return false;
        }

        return true;
    }

    private static bool PlaceCityBlockIn(Span<byte> plan, int cellCount, byte blockType, ref uint seed)
    {
        if (cellCount <= 0)
        {
            seed = (uint)((ulong)seed * ArenaRng.Multiplier);
            return false;
        }

        if (!HasEmptyPlanCell(plan, cellCount))
            return false;

        var savedSeed = seed;
        var power = 1u;
        var steps = 0u;

        for (var attempt = 0; attempt < RerollSafetyLimit; attempt++)
        {
            var slot = NextRoll(ref seed) % cellCount;

            if ((sbyte)plan[slot] < 1)
            {
                plan[slot] = (byte)(blockType + 2);
                return true;
            }

            steps++;

            if (seed == savedSeed)
                break;

            if (steps == power)
            {
                savedSeed = seed;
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

    private static string? SelectCityBlockName(byte cell, WorldTables tables, ref uint seed)
    {
        if (cell < 2)
            return null;

        var codeIdx = cell - 2;
        var codes = tables.CityBlockCodes;
        var varCounts = tables.CityBlockVariationCounts;

        if ((uint)codeIdx >= (uint)codes.Length || (uint)codeIdx >= (uint)varCounts.Length)
            return null;

        var rotRoll = NextRoll(ref seed);
        var rotChar = (char)('a' + (rotRoll & 3));
        var varRoll = NextRoll(ref seed);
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

    private static ushort NextRoll(ref uint seed)
    {
        seed = (uint)((ulong)seed * ArenaRng.Multiplier);
        return (ushort)(seed >> 16);
    }
}
