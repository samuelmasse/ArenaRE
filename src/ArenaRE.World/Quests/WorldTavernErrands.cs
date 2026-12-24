namespace ArenaRE;

/// <summary>Tavern errand generation, tavernkeeper offer queuing, acceptance, and refusal flow.</summary>
[World]
public class WorldTavernErrands(ArenaRng rng, WorldQuests quests, WorldQuestRolls rolls)
{
    /// <summary>Generates a randomly rolled Tavern errand into a free errand slot.</summary>
    public bool TryGenerateTavernErrand(
        byte currentLocationId,
        uint currentMinutes,
        byte playerLevel,
        CityBuildingDirectory buildings,
        out int slotIndex) =>
        TryGenerateTavernErrandCore(currentLocationId, currentMinutes, playerLevel, buildings, out slotIndex, null);

    /// <summary>Generates a Tavern errand of explicit <paramref name="forcedStage"/> into a free errand slot.</summary>
    public bool TryGenerateTavernErrand(
        byte currentLocationId,
        uint currentMinutes,
        byte playerLevel,
        CityBuildingDirectory buildings,
        out int slotIndex,
        QuestStage forcedStage) =>
        TryGenerateTavernErrandCore(currentLocationId, currentMinutes, playerLevel, buildings, out slotIndex, forcedStage);

    /// <summary>Enqueues all offered Tavern errands whose giver matches <paramref name="rawTalkerId"/>.</summary>
    public ushort QueueTavernErrandOffers(ushort rawTalkerId)
    {
        ushort queued = 0;
        var talker = QuestRules.DecodeTalkerId(rawTalkerId);
        var errands = quests.Slots.TavernErrands;

        for (var i = 0; i < QuestRules.QuestSlotCount; i++)
        {
            ref var rec = ref errands[i];

            if (rec.Header.Kind != QuestKind.Offered || talker != (ushort)(rec.Endpoints.Giver & 0xFFFFu))
                continue;

            var textCode = (ushort)((ushort)rec.Header.Stage + QuestRules.TextErrandOfferBase);
            quests.Slots.QuestQueue.Add(new(textCode, true, i));
            queued++;
        }

        return queued;
    }

    /// <summary>Accepts an offered Tavern errand, allocating an Escort face if required and syncing active sidequests.</summary>
    public QuestOfferOutcome AcceptTavernErrand(
        int slotIndex,
        int currentProvince,
        uint currentMinutes,
        CityDataTable? cityData,
        out ushort acceptTextId,
        out ushort logTextId)
    {
        acceptTextId = QuestRules.TextAcceptErrand;
        logTextId = 0;

        if ((uint)slotIndex >= QuestRules.QuestSlotCount)
            return QuestOfferOutcome.Faulted;

        ref var rec = ref quests.Slots.TavernErrands[slotIndex];

        if (rec.Header.Kind != QuestKind.Offered)
            return QuestOfferOutcome.Faulted;

        if (rec.Header.Stage == QuestStage.Escort)
        {
            var face = rolls.RollNpcFace((ushort)currentProvince);

            if (!face.HasValue || face.Value.FreeSlot >= QuestRules.ActiveFaceSlotCount)
                return QuestOfferOutcome.Faulted;

            var itemByte = face.Value.FaceId;

            if (rec.PersonSex != 0)
                itemByte |= 0x80;

            quests.Slots.ActiveFaces[face.Value.FreeSlot] = itemByte;
            rec.Endpoints.ItemId = itemByte;
        }

        rec.Header.Kind = QuestKind.Active;
        quests.Slots.LastFallbackErrandSlot = slotIndex;
        logTextId = (ushort)((ushort)rec.Header.Stage + QuestRules.TextQuestLogBase + QuestRules.TextErrandLogDelta);
        quests.Slots.SyncSideQuestsView(currentMinutes, cityData);
        return QuestOfferOutcome.Accepted;
    }

    /// <summary>Declines an offered Tavern errand, freeing the slot and returning refusal text ID.</summary>
    public QuestOfferOutcome DeclineTavernErrand(int slotIndex, out ushort refusalTextId)
    {
        refusalTextId = QuestRules.TextNonPalaceRefused;

        if ((uint)slotIndex >= QuestRules.QuestSlotCount)
            return QuestOfferOutcome.Faulted;

        quests.Slots.TavernErrands[slotIndex].Header.Kind = QuestKind.Free;
        quests.Slots.LastFallbackErrandSlot = slotIndex;
        return QuestOfferOutcome.Declined;
    }

    private bool TryGenerateTavernErrandCore(
        byte currentLocationId,
        uint currentMinutes,
        byte playerLevel,
        CityBuildingDirectory buildings,
        out int slotIndex,
        QuestStage? forcedStage)
    {
        slotIndex = quests.Slots.FindFreeTavernErrandSlot();

        if (slotIndex < 0 || buildings.Taverns.Count == 0)
            return false;

        var startNoon = QuestRules.ComputeQuestStartNoon(currentMinutes);

        if (!startNoon.HasValue)
            return false;

        ref var rec = ref quests.Slots.TavernErrands[slotIndex];
        rec = default;
        rec.Header.Word0 = rng.Seed;
        rec.Header.Flags = TavernErrandRecord.InitialFlags;
        rec.Header.StartMinutes = startNoon.Value;
        rec.Endpoints.ItemId = QuestRules.NoQuestItem;

        if (!TryPickUnusedTavernGiver(buildings.Taverns, out var chosenGiver))
        {
            rec = default;
            slotIndex = -1;
            return false;
        }

        rec.Endpoints.Giver = chosenGiver;
        rec.Endpoints.GiverLocationId = currentLocationId;
        rec.Endpoints.TargetLocationId = currentLocationId;

        var chosenStage = forcedStage ?? RollRandomErrandStage();

        if (!PopulateErrandStage(ref rec, chosenStage, playerLevel, buildings))
        {
            rec = default;
            slotIndex = -1;
            return false;
        }

        return true;
    }

    private bool TryPickUnusedTavernGiver(IReadOnlyList<uint> taverns, out uint chosenGiver)
    {
        chosenGiver = 0;

        for (var guard = 0; guard < 1024; guard++)
        {
            var candidate = taverns[rng.Range(0, taverns.Count)];

            if (!IsGiverTaken(candidate))
            {
                chosenGiver = candidate;
                return true;
            }

            if (!HasAnyFreeTavern(taverns))
                return false;
        }

        return false;
    }

    private bool IsGiverTaken(uint candidate)
    {
        var errands = quests.Slots.TavernErrands;

        for (var i = 0; i < QuestRules.QuestSlotCount; i++)
        {
            if (errands[i].Endpoints.Giver == candidate)
                return true;
        }

        return false;
    }

    private bool HasAnyFreeTavern(IReadOnlyList<uint> taverns)
    {
        for (var i = 0; i < taverns.Count; i++)
        {
            if (!IsGiverTaken(taverns[i]))
                return true;
        }

        return false;
    }

    private QuestStage RollRandomErrandStage()
    {
        var sort = 0;

        for (var guard = 0; guard < 1024; guard++)
        {
            var rolled = rng.Range(0, 4);

            if (rolled != 2)
            {
                sort = rolled;
                break;
            }
        }

        return sort switch
        {
            0 => QuestStage.FindOneWay,
            1 => QuestStage.FindRoundTrip,
            _ => QuestStage.Escort,
        };
    }

    private bool PopulateErrandStage(
        ref TavernErrandRecord rec,
        QuestStage stage,
        byte playerLevel,
        CityBuildingDirectory buildings) =>
        stage switch
        {
            QuestStage.FindOneWay => MakeErrandFind(ref rec, QuestStage.FindOneWay, playerLevel, buildings),
            QuestStage.FindRoundTrip => MakeErrandFind(ref rec, QuestStage.FindRoundTrip, playerLevel, buildings),
            QuestStage.Escort => MakeErrandEscort(ref rec, playerLevel, buildings),
            _ => false,
        };

    private bool MakeErrandFind(ref TavernErrandRecord rec, QuestStage stage, byte playerLevel, CityBuildingDirectory buildings)
    {
        rec.Header.Stage = stage;
        rolls.RollErrandNameSeed(ref rec);

        if (!PickErrandGoal(ref rec, buildings))
            return false;

        rec.Header.SubValue = (ushort)rng.Range(0, 10);
        QuestRules.SetErrandDeadline(ref rec);
        rolls.RollErrandReward(ref rec, playerLevel);
        return true;
    }

    private bool MakeErrandEscort(ref TavernErrandRecord rec, byte playerLevel, CityBuildingDirectory buildings)
    {
        rec.Header.Stage = QuestStage.Escort;
        rolls.RollErrandNameSeed(ref rec);
        rolls.RollErrandEscortSize(ref rec);

        if (!PickErrandGoal(ref rec, buildings))
            return false;

        QuestRules.SetErrandDeadline(ref rec);
        rolls.RollErrandReward(ref rec, playerLevel);
        return true;
    }

    private bool PickErrandGoal(ref TavernErrandRecord rec, CityBuildingDirectory buildings)
    {
        var giver = rec.Endpoints.Giver;

        for (var guard = 0; guard < 1024; guard++)
        {
            var goalKind = (QuestGoalKind)rng.Range(0, 4);
            rec.Header.GoalKind = goalKind;

            if (goalKind == QuestGoalKind.Palace)
            {
                rec.Endpoints.Goal = buildings.PalaceSquare;
                return true;
            }

            var list = goalKind switch
            {
                QuestGoalKind.Temple => buildings.Temples,
                QuestGoalKind.EquipmentStore => buildings.Stores,
                _ => buildings.Taverns,
            };

            if (list.Count == 0)
                return false;

            var candidate = list[rng.Range(0, list.Count)];

            if (candidate != giver)
            {
                rec.Endpoints.Goal = candidate;
                return true;
            }
        }

        return false;
    }
}
