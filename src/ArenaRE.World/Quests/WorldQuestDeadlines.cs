namespace ArenaRE;

/// <summary>Palace quest failure history, hourly Palace deadlines, daily Tavern errand expiration, and ambush resolution.</summary>
[World]
public class WorldQuestDeadlines(AppArenaContent content, ArenaRng rng, WorldQuests quests)
{
    private QuestCatalog Tables => content.Catalog.Tables.Domains.WorldDomain.Quests;

    /// <summary>Fails a Palace quest slot, logs failed history, and decrements origin CITYDATA flags.</summary>
    public void FailPalaceQuest(
        int slotIndex,
        uint currentMinutes,
        CityDataTable? cityData,
        out CityDataTable? updatedCityData) =>
        FailPalaceQuest(slotIndex, currentMinutes, cityData, out updatedCityData, false);

    /// <summary>Fails a Palace quest slot with configurable quest-item cleanup behavior.</summary>
    public void FailPalaceQuest(
        int slotIndex,
        uint currentMinutes,
        CityDataTable? cityData,
        out CityDataTable? updatedCityData,
        bool fixQuestItemEnd)
    {
        updatedCityData = cityData;

        if ((uint)slotIndex >= QuestRules.QuestSlotCount)
            return;

        ref var rec = ref quests.Slots.PalaceQuests[slotIndex];
        var stage = rec.Header.Stage;

        if (stage is QuestStage.Escort or QuestStage.Fetch or QuestStage.Rescue)
            quests.Slots.FreeQuestItem(rec.Endpoints.ItemId, ref quests.ArtifactQuest, fixQuestItemEnd);

        rec.Header.Kind = QuestKind.Failed;
        var placeByte = rec.Endpoints.GiverLocationId;
        RecordFailedHistory(stage, placeByte, currentMinutes);

        if (cityData != null)
            updatedCityData = QuestMapRules.AdjustCityLocationFlags(cityData, placeByte >> 5, placeByte & 0x1F, flags => (byte)(flags - 1));

        quests.Slots.SyncSideQuestsView(currentMinutes, updatedCityData);
    }

    /// <summary>Clears Palace quest slots whose 100-day failed history record has expired.</summary>
    public ushort ForgetExpiredFailedQuests(uint currentMinutes) => ForgetExpiredFailedQuests(currentMinutes, false);

    /// <summary>Clears expired failed Palace quest slots with configurable stage lookup behavior.</summary>
    public ushort ForgetExpiredFailedQuests(uint currentMinutes, bool fixFailedStage)
    {
        ushort cleared = 0;
        var failed = quests.Slots.FailedQuests;
        var palaceQuests = quests.Slots.PalaceQuests;

        for (var i = 0; i < QuestRules.FailedQuestSlotCount; i++)
        {
            var entry = failed[i];

            if (currentMinutes < entry.ExpireMinutes)
                continue;

            var matched = quests.Slots.FindFailedQuestAt(entry.Stage, entry.Place, fixFailedStage);

            if (matched >= 0)
            {
                palaceQuests[matched] = default;
                cleared++;
            }
        }

        return cleared;
    }

    /// <summary>Evaluates hourly Palace quest deadlines using classic quest-item cleanup rules.</summary>
    public IReadOnlyList<QuestDeadlineEvent> CheckHourlyPalaceQuests(
        uint currentMinutes,
        CityDataTable? cityData,
        out CityDataTable? updatedCityData) =>
        CheckHourlyPalaceQuests(currentMinutes, cityData, out updatedCityData, false);

    /// <summary>Evaluates hourly Palace quest deadlines (Escort warnings/fails, Fetch grace day, Rescue/Find expiry).</summary>
    public IReadOnlyList<QuestDeadlineEvent> CheckHourlyPalaceQuests(
        uint currentMinutes,
        CityDataTable? cityData,
        out CityDataTable? updatedCityData,
        bool fixQuestItemEnd)
    {
        updatedCityData = cityData;
        var events = new List<QuestDeadlineEvent>();
        var palaceQuests = quests.Slots.PalaceQuests;

        for (var i = 0; i < QuestRules.QuestSlotCount; i++)
        {
            ref var rec = ref palaceQuests[i];

            if (rec.Header.Kind != QuestKind.Active)
                continue;

            var stage = rec.Header.Stage;

            if (EvaluateHourlyDeadline(ref rec, i, currentMinutes, events, out var failText))
            {
                FailPalaceQuest(i, currentMinutes, updatedCityData, out updatedCityData, fixQuestItemEnd);
                events.Add(new(QuestDeadlineEventKind.PalaceQuestFailed, i, stage, failText));
            }
        }

        return events;
    }

    /// <summary>Evaluates daily Tavern errand deadlines outside rest.</summary>
    public IReadOnlyList<QuestDeadlineEvent> CheckDailyTavernErrands(uint currentMinutes) =>
        CheckDailyTavernErrands(currentMinutes, false, false);

    /// <summary>Evaluates daily Tavern errand deadlines, expiring overdue errands and freeing Escort faces.</summary>
    public IReadOnlyList<QuestDeadlineEvent> CheckDailyTavernErrands(uint currentMinutes, bool isResting, bool fixQuestItemEnd)
    {
        var offsets = Tables.Misc.DailyStageTextOffsets;
        var events = new List<QuestDeadlineEvent>();
        var errands = quests.Slots.TavernErrands;

        for (var i = 0; i < QuestRules.QuestSlotCount; i++)
        {
            ref var rec = ref errands[i];

            if (rec.Header.Kind == QuestKind.Free || currentMinutes <= rec.Header.DeadlineMinutes)
                continue;

            if (rec.Header.Kind == QuestKind.Active)
            {
                var stage = rec.Header.Stage;
                var textId = (int)stage != 2 && isResting
                    ? QuestRules.TextDailyRestExpire
                    : (ushort)(QuestRules.TextDailyStageBase + ((int)stage < offsets.Length ? offsets[(int)stage] : (byte)0));

                if (stage == QuestStage.Escort)
                    quests.Slots.FreeQuestItem(rec.Endpoints.ItemId, ref quests.ArtifactQuest, fixQuestItemEnd);

                events.Add(new(QuestDeadlineEventKind.TavernErrandExpired, i, stage, textId));
            }

            rec.Header.Flags = 0;
        }

        quests.Slots.SyncSideQuestsView(currentMinutes, null);
        return events;
    }

    /// <summary>Resolves an active Palace quest ambush encounter without an active encounter collision filter.</summary>
    public QuestAmbushResult ResolveQuestAmbush(ushort ambushRow, byte playerLevel, bool isNight) =>
        ResolveQuestAmbush(ambushRow, playerLevel, isNight, null);

    /// <summary>Resolves an active Palace quest ambush encounter and rolls the next ambush countdown.</summary>
    public QuestAmbushResult ResolveQuestAmbush(
        ushort ambushRow,
        byte playerLevel,
        bool isNight,
        byte? activeEncounterCreatureType)
    {
        var tables = Tables;
        var roll = (ushort)rng.Range(0, 4);
        var entry = QuestTableRules.LookupAmbushEntry(ambushRow, playerLevel, roll, tables);
        var skippedDaytime = !isNight && QuestTableRules.IsDayExcludedCreature(entry.CreatureType, tables);
        var skippedSameType = !skippedDaytime
            && activeEncounterCreatureType.HasValue
            && activeEncounterCreatureType.Value == entry.CreatureType;
        var triggered = !skippedDaytime && !skippedSameType;

        var nextCd = (byte)(rng.Range(QuestRules.AmbushCountdownMin, QuestRules.AmbushCountdownMaxExcl) & 0xFF);
        quests.Runtime.AmbushCountdown = nextCd;
        var textId = (ushort)(QuestRules.TextAmbushBase + ambushRow);
        return new(entry.CreatureType, entry.Count, entry.Level, triggered, skippedDaytime, skippedSameType, nextCd, textId);
    }

    private void RecordFailedHistory(QuestStage stage, byte placeByte, uint currentMinutes)
    {
        var failed = quests.Slots.FailedQuests;
        var freeIdx = -1;

        for (var i = 0; i < QuestRules.FailedQuestSlotCount; i++)
        {
            if (failed[i].Stage == FailedQuestHistoryEntry.EmptyStage)
            {
                freeIdx = i;
                break;
            }
        }

        if (freeIdx < 0)
        {
            for (var i = 0; i < QuestRules.FailedQuestSlotCount - 1; i++)
                failed[i] = failed[i + 1];

            freeIdx = QuestRules.FailedQuestSlotCount - 2;
        }

        var expiry = currentMinutes + FailedQuestHistoryEntry.RetentionMinutes;
        failed[freeIdx] = new((byte)stage, placeByte, expiry);
    }

    private static bool EvaluateHourlyDeadline(
        ref PalaceQuestRecord rec,
        int slotIndex,
        uint currentMinutes,
        List<QuestDeadlineEvent> events,
        out ushort? failText)
    {
        failText = null;
        var stage = rec.Header.Stage;
        var deadline = rec.Header.DeadlineMinutes;
        var goalDone = rec.Header.GoalReached;

        if (stage == QuestStage.Escort)
            return EvaluateEscortHourlyDeadline(ref rec, slotIndex, currentMinutes, deadline, events, out failText);

        if (stage == QuestStage.Fetch)
        {
            if (currentMinutes < deadline + MainQuestCatalog.MinutesPerDay)
                return false;

            if (goalDone)
                failText = QuestRules.TextFetchFailed;

            return true;
        }

        if (stage is QuestStage.Rescue or QuestStage.FindRoundTrip)
        {
            if (currentMinutes < deadline)
                return false;

            if (goalDone)
                failText = stage == QuestStage.Rescue ? QuestRules.TextRescueFailed : QuestRules.TextFindRoundTripFailed;

            return true;
        }

        return !(stage == QuestStage.Guard && goalDone) && currentMinutes >= deadline;
    }

    private static bool EvaluateEscortHourlyDeadline(
        ref PalaceQuestRecord rec,
        int slotIndex,
        uint currentMinutes,
        uint deadline,
        List<QuestDeadlineEvent> events,
        out ushort? failText)
    {
        failText = null;

        if (currentMinutes < deadline - MainQuestCatalog.MinutesPerDay)
            return false;

        if (deadline < currentMinutes)
        {
            if (!rec.Header.Warned)
            {
                rec.Header.Warned = true;
                events.Add(new(QuestDeadlineEventKind.EscortWarning, slotIndex, QuestStage.Escort, QuestRules.TextEscortWarning));
            }

            return false;
        }

        failText = QuestRules.TextEscortFailed;
        return true;
    }
}
