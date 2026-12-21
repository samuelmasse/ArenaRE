namespace ArenaRE;

/// <summary>Procedural generator for all 6 Palace radiant quest types (FindOneWay, FindRoundTrip, Escort, Fetch, Rescue, Guard).</summary>
[World]
public class WorldPalaceQuestGenerator(
    AppArenaContent content,
    ArenaRng rng,
    WorldQuests quests,
    WorldQuestRolls rolls)
{
    private QuestCatalog Tables => content.Catalog.Tables.Domains.WorldDomain.Quests;

    /// <summary>Generates a randomly rolled Palace radiant quest into a free Palace quest slot.</summary>
    public bool TryGeneratePalaceQuest(
        int currentProvince,
        byte currentLocationId,
        uint locationSeed,
        int settlementKind,
        uint currentMinutes,
        byte playerLevel,
        int playerClassIndex,
        CityDataTable? cityData,
        Func<byte, CityBuildingDirectory?>? buildCityInfo,
        out int slotIndex)
    {
        var args = new GenerationArgs(
            currentProvince,
            currentLocationId,
            locationSeed,
            settlementKind,
            playerLevel,
            playerClassIndex,
            cityData,
            buildCityInfo,
            null);
        return TryGenerateCore(args, currentMinutes, null, out slotIndex);
    }

    /// <summary>Generates a randomly rolled Palace radiant quest stamped with explicit <paramref name="questSeedScratch"/>.</summary>
    public bool TryGeneratePalaceQuest(
        int currentProvince,
        byte currentLocationId,
        uint locationSeed,
        int settlementKind,
        uint currentMinutes,
        byte playerLevel,
        int playerClassIndex,
        CityDataTable? cityData,
        Func<byte, CityBuildingDirectory?>? buildCityInfo,
        uint questSeedScratch,
        out int slotIndex)
    {
        var args = new GenerationArgs(
            currentProvince,
            currentLocationId,
            locationSeed,
            settlementKind,
            playerLevel,
            playerClassIndex,
            cityData,
            buildCityInfo,
            questSeedScratch);
        return TryGenerateCore(args, currentMinutes, null, out slotIndex);
    }

    /// <summary>Generates a Palace radiant quest of explicit <paramref name="forcedStage"/> into a free Palace quest slot.</summary>
    public bool TryGeneratePalaceQuest(
        int currentProvince,
        byte currentLocationId,
        uint locationSeed,
        int settlementKind,
        uint currentMinutes,
        byte playerLevel,
        int playerClassIndex,
        CityDataTable? cityData,
        Func<byte, CityBuildingDirectory?>? buildCityInfo,
        out int slotIndex,
        QuestStage forcedStage)
    {
        var args = new GenerationArgs(
            currentProvince,
            currentLocationId,
            locationSeed,
            settlementKind,
            playerLevel,
            playerClassIndex,
            cityData,
            buildCityInfo,
            null);
        return TryGenerateCore(args, currentMinutes, forcedStage, out slotIndex);
    }

    private bool TryGenerateCore(in GenerationArgs a, uint currentMinutes, QuestStage? forcedStage, out int slotIndex)
    {
        slotIndex = quests.Slots.FindFreePalaceQuestSlot();

        if (slotIndex < 0)
            return false;

        var startNoon = QuestRules.ComputeQuestStartNoon(currentMinutes);

        if (!startNoon.HasValue)
            return false;

        ref var rec = ref quests.Slots.PalaceQuests[slotIndex];
        InitializeBlankRecord(ref rec, a.Province, a.LocationId, a.LocationSeed, startNoon.Value, a.Word0Override);
        var stage = forcedStage ?? RollRandomPalaceStage();
        var worldPos = QuestMapRules.ResolveLocationWorldPos(a.CityData, a.Province, a.LocationId);

        if (!PopulateStage(ref rec, stage, in a, worldPos))
        {
            rec = default;
            slotIndex = -1;
            return false;
        }

        quests.Runtime.AmbushCountdown = QuestRules.AmbushNewQuestCountdown;
        return true;
    }

    private void InitializeBlankRecord(
        ref PalaceQuestRecord rec,
        int province,
        byte locationId,
        uint locationSeed,
        uint startNoon,
        uint? word0Override)
    {
        rec = default;
        rec.Header.Word0 = word0Override ?? rng.Seed;
        rec.Header.Flags = (ushort)((ushort)QuestKind.Offered << 6);
        rec.Header.StartMinutes = startNoon;
        rec.Header.QuestSeed = locationSeed;
        rec.Endpoints.ItemId = QuestRules.NoQuestItem;
        rec.Endpoints.GiverLocationId = locationId;
        var provinceBits = (byte)((province & 0x07) << 5);
        rec.Endpoints.TargetLocationId = (byte)(((byte)(locationId + 1) & 0x1F) | provinceBits);
        rec.Endpoints.Giver = PalaceQuestRecord.PalaceGiverDword;
    }

    private QuestStage RollRandomPalaceStage()
    {
        var sortIndex = 0;

        for (var guard = 0; guard < 1024; guard++)
        {
            var rolled = rng.Range(0, 7);

            if (rolled != 2)
            {
                sortIndex = rolled;
                break;
            }
        }

        return sortIndex switch
        {
            0 => QuestStage.FindOneWay,
            1 => QuestStage.FindRoundTrip,
            3 => QuestStage.Escort,
            4 => QuestStage.Fetch,
            5 => QuestStage.Rescue,
            _ => QuestStage.Guard,
        };
    }

    private bool PopulateStage(ref PalaceQuestRecord rec, QuestStage stage, in GenerationArgs a, Vec2i worldPos) =>
        stage switch
        {
            QuestStage.FindOneWay => MakeFindQuest(ref rec, false, in a, worldPos),
            QuestStage.FindRoundTrip => MakeFindQuest(ref rec, true, in a, worldPos),
            QuestStage.Escort => MakeEscortQuest(ref rec, in a, worldPos),
            QuestStage.Fetch => MakeFetchQuest(ref rec, in a, worldPos),
            QuestStage.Rescue => MakeRescueQuest(ref rec, in a, worldPos),
            QuestStage.Guard => MakeGuardQuest(ref rec, in a, worldPos),
            _ => false,
        };

    private bool MakeFindQuest(ref PalaceQuestRecord rec, bool roundTrip, in GenerationArgs a, Vec2i worldPos)
    {
        rec.Header.Stage = roundTrip ? QuestStage.FindRoundTrip : QuestStage.FindOneWay;

        if (!rolls.PickQuestSize(ref rec) || !PickQuestGoal(ref rec, in a))
            return false;

        rec.Header.SubValue = QuestTableRules.PickWeightedTableIndex(rng, Tables.Rolls.QuestAmountsTable) ?? 0;
        QuestRules.SetPalaceQuestDeadline(ref rec, roundTrip, worldPos, a.PlayerLevel, a.ClassIndex, a.CityData);
        rolls.RollQuestAmbushRow(ref rec);
        rolls.RollFindQuestReward(ref rec, a.PlayerLevel, a.SettlementKind);
        return true;
    }

    private bool MakeEscortQuest(ref PalaceQuestRecord rec, in GenerationArgs a, Vec2i worldPos)
    {
        rec.Header.Stage = QuestStage.Escort;

        if (!rolls.RollQuestDailyPay(ref rec, a.PlayerLevel).HasValue)
            return false;

        if (!rolls.PickQuestSize(ref rec) || !PickQuestGoal(ref rec, in a))
            return false;

        QuestRules.SetPalaceQuestDeadline(ref rec, false, worldPos, a.PlayerLevel, a.ClassIndex, a.CityData);
        rolls.RollQuestAmbushRow(ref rec);
        return QuestRules.ComputeQuestDailyReward(ref rec, a.PlayerLevel).HasValue;
    }

    private bool MakeFetchQuest(ref PalaceQuestRecord rec, in GenerationArgs a, Vec2i worldPos)
    {
        rec.Header.Stage = QuestStage.Fetch;
        rec.Detail.TargetClass = (byte)(rng.Range(0, QuestRules.QuestItemIdRange) + QuestRules.QuestItemIdBase);
        rolls.InitQuestPersonGoal(ref rec);
        QuestRules.SetPalaceQuestDeadline(ref rec, true, worldPos, a.PlayerLevel, a.ClassIndex, a.CityData);

        if (!rolls.PickQuestSize(ref rec))
            return false;

        QuestRules.ComputeFetchQuestReward(ref rec, a.PlayerLevel);
        rolls.RollQuestItemKind(ref rec);
        rec.Endpoints.TargetLocationId = a.LocationId;
        return true;
    }

    private bool MakeRescueQuest(ref PalaceQuestRecord rec, in GenerationArgs a, Vec2i worldPos)
    {
        rec.Header.Stage = QuestStage.Rescue;

        if (!rolls.RollQuestDailyPay(ref rec, a.PlayerLevel).HasValue)
            return false;

        rolls.InitQuestPersonGoal(ref rec);

        if (!rolls.PickQuestSize(ref rec))
            return false;

        QuestRules.SetPalaceQuestDeadline(ref rec, true, worldPos, a.PlayerLevel, a.ClassIndex, a.CityData);
        rolls.RollQuestAmbushRow(ref rec);
        rolls.RollQuestItemKind(ref rec);

        if (!QuestRules.ComputeQuestDailyReward(ref rec, a.PlayerLevel).HasValue)
            return false;

        rec.Endpoints.TargetLocationId = a.LocationId;
        return true;
    }

    private bool MakeGuardQuest(ref PalaceQuestRecord rec, in GenerationArgs a, Vec2i worldPos)
    {
        rec.Header.Stage = QuestStage.Guard;

        if (!rolls.PickGuardQuestRank(ref rec, a.PlayerLevel).HasValue)
            return false;

        rec.Header.GoalKind = QuestGoalKind.Person;
        rec.Detail.PersonVariant = 2;
        QuestRules.SetPalaceQuestDeadline(ref rec, false, worldPos, a.PlayerLevel, a.ClassIndex, a.CityData);
        QuestRules.ComputeGuardQuestReward(ref rec, a.PlayerLevel);
        rec.Endpoints.TargetLocationId = a.LocationId;
        return true;
    }

    private bool PickQuestGoal(ref PalaceQuestRecord rec, in GenerationArgs a)
    {
        var targetPlace = rolls.RollOtherProvincePlace(a.Province, a.LocationId);

        if (!targetPlace.HasValue)
            return false;

        rec.Endpoints.TargetLocationId = targetPlace.Value;
        var dir = a.BuildCityInfo?.Invoke(targetPlace.Value) ?? new([], [], [], 0, 0);
        var d100 = (ushort)(rng.Next() % 100);
        var levelLimit = (ushort)((byte)(a.PlayerLevel + 1) * 5);
        var nearFlag = (short)d100 <= (short)levelLimit ? (byte)1 : (byte)0;
        var goalKind = RollGoalKind();

        rec.Header.GoalKind = goalKind;
        rec.Detail.NearFlag = nearFlag;

        if (goalKind is QuestGoalKind.Palace or QuestGoalKind.None)
        {
            rec.Endpoints.Goal = (rec.Header.Word0 & 0xFFFF_0000u) | 1u;
            return true;
        }

        return PickCityBuildingGoal(ref rec, goalKind, dir);
    }

    private QuestGoalKind RollGoalKind()
    {
        var goalRoll = (byte)(rng.Range(0, 25) & 0xFF);
        var goalTable = Tables.Rolls.QuestGoalsTable;
        var pairIdx = 0;

        for (var i = 0; i + 1 < goalTable.Length; i += 2)
        {
            pairIdx = i;

            if (goalRoll <= goalTable[i])
                break;
        }

        return (QuestGoalKind)goalTable[pairIdx + 1];
    }

    private bool PickCityBuildingGoal(ref PalaceQuestRecord rec, QuestGoalKind goalKind, CityBuildingDirectory dir)
    {
        var tables = Tables;
        IReadOnlyList<uint> list;
        var filterExcluded = false;

        switch (goalKind)
        {
            case QuestGoalKind.Tavern:
                list = dir.Taverns;
                break;
            case QuestGoalKind.Temple:
                list = dir.Temples;
                break;
            case QuestGoalKind.EquipmentStore:
                list = dir.Stores;
                filterExcluded = HasNonExcludedStore(list, tables);
                break;
            default:
                return false;
        }

        if (list.Count == 0)
            return false;

        for (var guard = 0; guard < 1024; guard++)
        {
            var picked = rng.Range(0, list.Count);
            var entry = list[picked];

            if (filterExcluded && QuestTableRules.IsExcludedStoreKind((byte)((entry >> 16) & 0xFF), tables))
                continue;

            rec.Endpoints.Goal = (entry & 0xFFFF_0000u) | (uint)(ushort)picked;
            return true;
        }

        return false;
    }

    private static bool HasNonExcludedStore(IReadOnlyList<uint> stores, QuestCatalog tables)
    {
        for (var i = 0; i < stores.Count; i++)
        {
            if (!QuestTableRules.IsExcludedStoreKind((byte)((stores[i] >> 16) & 0xFF), tables))
                return true;
        }

        return false;
    }

    private readonly record struct GenerationArgs(
        int Province,
        byte LocationId,
        uint LocationSeed,
        int SettlementKind,
        byte PlayerLevel,
        int ClassIndex,
        CityDataTable? CityData,
        Func<byte, CityBuildingDirectory?>? BuildCityInfo,
        uint? Word0Override);
}
