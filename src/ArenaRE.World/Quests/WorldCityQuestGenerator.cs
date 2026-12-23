namespace ArenaRE;

/// <summary>Generates per-city Palace radiant quest offers and Tavern errand offers upon entering a settlement.</summary>
public static class WorldCityQuestGenerator
{
    private const int ImperialProvinceIndex = 8;
    private const ushort PendingFlagJustLoaded = 0x4000;
    private const int PalaceQuestRollDivisor = 20;
    private const int CityPlanCells = 36;
    private const int BlockHeaderOffset = 6;
    private const int RerollSafetyLimit = 1 << 20;

    /// <summary>Populates offered Palace or Tavern quests and binds active Palace quest goals for the current settlement.</summary>
    public static void GeneratePlaceQuests(WorldSession session, AppArenaContent content)
    {
        GenerateNewPlaceQuests(session, content);
        BindActivePalaceQuestGoalsForCurrentCity(session);
    }

    /// <summary>Builds a <see cref="CityBuildingDirectory"/> with Mages Guild and Palace doorway squares mapped to classic slots.</summary>
    public static CityBuildingDirectory ResolveCityBuildingDirectory(WorldGeography geography)
    {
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

    private static void GenerateNewPlaceQuests(WorldSession session, AppArenaContent content)
    {
        if ((session.State.Flags.PendingFlags & PendingFlagJustLoaded) != 0)
            return;

        var placeDay = (ushort)session.Clock.SkyDay;

        if (placeDay == session.Quests.Slots.LastQuestPlaceDay)
            return;

        ClearInactivePlaceQuests(session, content);
        session.Quests.Slots.LastQuestPlaceDay = placeDay;

        var savedSeed = session.Rng.Seed;
        var ticks = session.Clock.BiosTicks;

        try
        {
            session.Rng.Seed = ticks;

            if (session.Geography.Location.ProvinceIndex == ImperialProvinceIndex)
                return;

            var questRoll = (byte)(session.Rng.Range(0, PalaceQuestRollDivisor) & 0xFF);
            var playerLevel = (byte)session.Player.Identity.Level;
            var dir = ResolveCityBuildingDirectory(session.Geography);
            var rolls = new WorldQuestRolls(content, session.Rng, session.Quests, session.State);

            if (questRoll < playerLevel && TryGenerateCityPalaceQuest(session, content, rolls, dir, playerLevel, ticks))
                return;

            GenerateCityTavernErrands(session, rolls, dir, playerLevel, ticks);
        }
        finally
        {
            session.Rng.Seed = savedSeed;
        }
    }

    private static void BindActivePalaceQuestGoalsForCurrentCity(WorldSession session)
    {
        var palaceQuests = session.Quests.Slots.PalaceQuests;
        var placeByte = (byte)(session.Geography.Location.LocationId & 0xFF);
        CityBuildingDirectory? cachedDir = null;

        for (var i = 0; i < QuestRules.QuestSlotCount; i++)
        {
            ref var rec = ref palaceQuests[i];

            if (rec.Header.Kind != QuestKind.Active || rec.Endpoints.TargetLocationId != placeByte)
                continue;

            var dir = cachedDir ?? (cachedDir = ResolveCityBuildingDirectory(session.Geography)).Value;

            switch (rec.Header.GoalKind)
            {
                case QuestGoalKind.Tavern:
                    BindCityBuildingGoal(ref rec, dir.Taverns);
                    break;
                case QuestGoalKind.EquipmentStore:
                    BindCityBuildingGoal(ref rec, dir.Stores);
                    break;
                case QuestGoalKind.Temple:
                    BindCityBuildingGoal(ref rec, dir.Temples);
                    break;
                case QuestGoalKind.Palace:
                    rec.Endpoints.Goal = (rec.Endpoints.Goal & 0xFFFF_0000u) | dir.PalaceSquare;
                    break;
                case QuestGoalKind.None:
                    rec.Endpoints.Goal = (rec.Endpoints.Goal & 0xFFFF_0000u) | PalaceQuestRecord.PalaceGiverId;
                    break;
            }
        }
    }

    private static void BindCityBuildingGoal(ref PalaceQuestRecord rec, IReadOnlyList<uint> list)
    {
        if (list.Count == 0)
            return;

        var wantedPair = (ushort)(rec.Endpoints.Goal >> 16);

        for (var i = 0; i < list.Count; i++)
        {
            if ((ushort)(list[i] >> 16) == wantedPair)
            {
                rec.Endpoints.Goal = (rec.Endpoints.Goal & 0xFFFF_0000u) | (list[i] & 0xFFFFu);
                return;
            }
        }

        rec.Endpoints.Goal = list[0];
    }

    private static void ClearInactivePlaceQuests(WorldSession session, AppArenaContent content)
    {
        var deadlines = new WorldQuestDeadlines(content, session.Rng, session.Quests);
        var talkQueue = new WorldQuestTalkQueue(session.Quests, deadlines);
        talkQueue.ClearPlaceQuests(session.Clock.TotalMinutes, false);
    }

    private static bool TryGenerateCityPalaceQuest(
        WorldSession session,
        AppArenaContent content,
        WorldQuestRolls rolls,
        CityBuildingDirectory dir,
        byte playerLevel,
        uint ticks)
    {
        if (session.Quests.Slots.FindFreePalaceQuestSlot() < 0)
            return false;

        var geo = session.Geography;
        var generator = new WorldPalaceQuestGenerator(content, session.Rng, session.Quests, rolls);
        var locSeed = geo.Place.LocationNameSeed != 0u ? geo.Place.LocationNameSeed : geo.Location.LocationSeed;
        return generator.TryGeneratePalaceQuest(
            geo.Location.ProvinceIndex,
            (byte)geo.Location.LocationId,
            locSeed,
            geo.Location.LocationKind,
            session.Clock.TotalMinutes,
            geo.Weather.WeatherByRegion,
            playerLevel,
            session.Player.Identity.ClassIndex,
            session.ActiveCityData,
            targetId => BuildTargetCityBuildingDirectory(session, content, dir, targetId),
            ticks,
            out _);
    }

    private static CityBuildingDirectory BuildTargetCityBuildingDirectory(
        WorldSession session,
        AppArenaContent content,
        CityBuildingDirectory currentDir,
        byte targetLocationId)
    {
        if (targetLocationId == (byte)(session.Geography.Location.LocationId & 0xFF))
            return currentDir;

        var cityData = session.ActiveCityData;
        var targetProv = targetLocationId >> 5;
        var targetLocal = targetLocationId & 0x1F;

        if (!content.IsLoaded || cityData == null || (uint)targetProv >= (uint)cityData.Provinces.Count)
            return currentDir;

        var locations = cityData.Provinces[targetProv].Locations;

        if ((uint)targetLocal >= (uint)locations.Count)
            return currentDir;

        var localPos = locations[targetLocal].Position;
        var worldTables = content.Catalog.Tables.World;
        ResolveTargetCityPlanSpec(targetLocationId, worldTables.PlainCityTemplateIds, out var dim, out var reserveList);

        var planSeed = ((uint)(ushort)localPos.X << 16) | (ushort)localPos.Y;
        var infoRng = ArenaRng.FromSeed(planSeed);
        AccumulateTargetHeaderCounts(
            content,
            worldTables,
            dim,
            reserveList,
            infoRng,
            out var headerTaverns,
            out var headerStores,
            out var headerTemples);

        var taverns = RollBuildingEntries(
            Math.Min(headerTaverns, currentDir.Taverns.Count),
            currentDir.Taverns,
            0x17,
            0x17,
            false,
            ArenaRng.FromSeed(infoRng.Seed));
        var stores = RollBuildingEntries(
            Math.Min(headerStores, currentDir.Stores.Count),
            currentDir.Stores,
            0x14,
            0x0A,
            false,
            ArenaRng.FromSeed(planSeed));
        var temples = RollBuildingEntries(
            Math.Min(headerTemples, currentDir.Temples.Count),
            currentDir.Temples,
            3,
            2,
            true,
            ArenaRng.FromSeed(planSeed));

        if (temples.Count > 0 && targetLocationId is 0x02 or 0xE0)
        {
            var fixedPair = targetLocationId == 0x02 ? 0x0701u : 0x0802u;
            temples[0] = (temples[0] & 0xFFFFu) | (fixedPair << 16);
        }

        return new(taverns, temples, stores, currentDir.PalaceSquare, currentDir.SpecialSquare);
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

    private static void AccumulateTargetHeaderCounts(
        AppArenaContent content,
        WorldTables worldTables,
        int dim,
        int reserveListIndex,
        ArenaRng infoRng,
        out int headerTaverns,
        out int headerStores,
        out int headerTemples)
    {
        headerTaverns = 0;
        headerStores = 0;
        headerTemples = 0;

        Span<byte> plan = stackalloc byte[CityPlanCells];
        ReserveCityBlocks(plan, reserveListIndex, worldTables);
        var cellCount = dim * dim;

        for (var i = 0; i < cellCount; i++)
        {
            if (plan[i] != 1)
                plan[i] = 0;
        }

        if (!PopulatePlanCells(plan, cellCount, worldTables.CityBlockFillTable, infoRng))
            return;

        for (var i = 0; i < cellCount; i++)
        {
            var blockName = SelectCityBlockName(plan[i], worldTables, infoRng);

            if (blockName == null || !content.Archive.TryReadAllBytes(blockName, out var bytes))
                continue;

            if (bytes.Length < BlockHeaderOffset + 0x21)
                continue;

            headerTaverns += BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(BlockHeaderOffset + 0x1B, 2));
            headerStores += BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(BlockHeaderOffset + 0x1D, 2));
            headerTemples += BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(BlockHeaderOffset + 0x1F, 2));
        }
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

        for (var i = 0; i < cellCount; i++)
        {
            if (plan[i] == 0)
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

    private static string? SelectCityBlockName(byte cell, WorldTables tables, ArenaRng rng)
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

    private static List<uint> RollBuildingEntries(
        int count,
        IReadOnlyList<uint> squareSource,
        byte die1,
        byte die2,
        bool isTemple,
        ArenaRng rng)
    {
        List<uint> result = [];
        var activeDie2 = die2;

        for (var i = 0; i < count; i++)
        {
            if (die1 == 0 || (result.Count > 0 && AreBuildingPairsExhausted(result, die1, activeDie2, isTemple)))
                break;

            if (!TryRollUniqueBuildingPair(result, die1, ref activeDie2, isTemple, rng, out var first, out var second))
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

    private static void GenerateCityTavernErrands(
        WorldSession session,
        WorldQuestRolls rolls,
        CityBuildingDirectory dir,
        byte playerLevel,
        uint ticks)
    {
        var tavernCount = dir.Taverns.Count;
        var quota = QuestRules.QuestSlotCount;

        if (tavernCount < QuestRules.QuestSlotCount)
        {
            var occupied = CountOccupiedErrandSlots(session.Quests.Slots.TavernErrands);
            quota = tavernCount - occupied;

            if (quota <= 0)
                return;
        }

        var errands = new WorldTavernErrands(session.Rng, session.Quests, rolls);
        var locId = (byte)session.Geography.Location.LocationId;

        for (var iter = 0; iter < quota; iter++)
        {
            if (session.Quests.Slots.FindFreeTavernErrandSlot() < 0)
                break;

            if (!errands.TryGenerateTavernErrand(locId, session.Clock.TotalMinutes, playerLevel, dir, out var slotIdx))
                break;

            session.Quests.Slots.TavernErrands[slotIdx].Header.Word0 = ticks;
        }
    }

    private static int CountOccupiedErrandSlots(TavernErrandRecord[] errands)
    {
        var count = 0;

        for (var i = 0; i < QuestRules.QuestSlotCount; i++)
        {
            if (errands[i].Header.Kind is QuestKind.Offered or QuestKind.Active)
                count++;
        }

        return count;
    }
}
