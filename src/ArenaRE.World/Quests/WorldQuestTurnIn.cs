namespace ArenaRE;

/// <summary>Active Tavern errand and Palace quest midpoint progression, turn-in, gold payout, and quest XP awards.</summary>
[World]
public class WorldQuestTurnIn(
    AppArenaContent content,
    WorldPlayer player,
    WorldQuests quests,
    WorldSessionState sessionState)
{
    private const ushort PendingFlagLevelCheck = 0b0000_0001_0000_0000;

    private QuestCatalog Tables => content.Catalog.Tables.Domains.WorldDomain.Quests;

    /// <summary>Advances or turns in all active Tavern errands and Palace quests at the current location and talker.</summary>
    public IReadOnlyList<QuestTurnInResult> AdvanceActiveQuests(
        byte currentLocationId,
        int buildingKind,
        ushort rawTalkerId,
        uint currentMinutes,
        CityDataTable? cityData) =>
        AdvanceActiveQuests(currentLocationId, buildingKind, rawTalkerId, currentMinutes, cityData, false);

    /// <summary>Advances or turns in all active Tavern errands and Palace quests matching location and talker.</summary>
    public IReadOnlyList<QuestTurnInResult> AdvanceActiveQuests(
        byte currentLocationId,
        int buildingKind,
        ushort rawTalkerId,
        uint currentMinutes,
        CityDataTable? cityData,
        bool fixQuestItemEnd)
    {
        var results = new List<QuestTurnInResult>();
        var talker = buildingKind == WorldGeography.BuildingKindPalace
            ? PalaceQuestRecord.PalaceGiverId
            : QuestRules.DecodeTalkerId(rawTalkerId);

        AdvanceErrandSlots(currentLocationId, talker, currentMinutes, cityData, fixQuestItemEnd, results);
        AdvancePalaceSlots(currentLocationId, talker, currentMinutes, cityData, fixQuestItemEnd, results);
        quests.Slots.SyncSideQuestsView(currentMinutes, cityData);
        return results;
    }

    /// <summary>Turns in the first matching active Palace quest at the current location and talker.</summary>
    public QuestTurnInResult TryTurnInPalaceQuest(
        byte currentLocationId,
        int buildingKind,
        ushort rawTalkerId,
        uint currentMinutes,
        CityDataTable? cityData) =>
        FindFirstTurnIn(AdvanceActiveQuests(currentLocationId, buildingKind, rawTalkerId, currentMinutes, cityData, false), false);

    /// <summary>Turns in the first matching active Tavern errand at the current location and talker.</summary>
    public QuestTurnInResult TryTurnInTavernErrand(
        byte currentLocationId,
        int buildingKind,
        ushort rawTalkerId,
        uint currentMinutes,
        CityDataTable? cityData) =>
        FindFirstTurnIn(AdvanceActiveQuests(currentLocationId, buildingKind, rawTalkerId, currentMinutes, cityData, false), true);

    /// <summary>Completes a specific Palace quest or Tavern errand slot, awarding gold and quest XP.</summary>
    public QuestTurnInResult CompleteSidequest(
        bool isErrand,
        int slotIndex,
        uint currentMinutes,
        CityDataTable? cityData) =>
        CompleteSidequest(isErrand, slotIndex, currentMinutes, cityData, false);

    /// <summary>Completes a specific Palace quest or Tavern errand slot with configurable face-free behavior.</summary>
    public QuestTurnInResult CompleteSidequest(
        bool isErrand,
        int slotIndex,
        uint currentMinutes,
        CityDataTable? cityData,
        bool fixQuestItemEnd)
    {
        if ((uint)slotIndex >= QuestRules.QuestSlotCount)
            return new(false, isErrand, -1, QuestStage.FindOneWay, default, 0, false);

        var (stage, reward, bonus) = isErrand
            ? CompleteErrandSlot(slotIndex, fixQuestItemEnd)
            : CompletePalaceSlot(slotIndex, fixQuestItemEnd);

        var textIdx = isErrand ? (int)stage + 7 : (int)stage;
        var completionTable = Tables.Misc.CompletionTextTable;
        var completionText = textIdx < completionTable.Length ? completionTable[textIdx] : (byte)0;
        var xpPerLevel = isErrand ? QuestRules.TavernErrandXpPerLevel : QuestRules.PalaceQuestXpPerLevel;
        player.Status.AwardQuestXp(player.Identity.Level, xpPerLevel);
        sessionState.Flags.PendingFlags |= PendingFlagLevelCheck;
        quests.Slots.SyncSideQuestsView(currentMinutes, cityData);
        return new(true, isErrand, slotIndex, stage, new(reward, bonus, xpPerLevel), completionText, false);
    }

    private void AdvanceErrandSlots(
        byte currentLocationId,
        ushort talker,
        uint currentMinutes,
        CityDataTable? cityData,
        bool fixQuestItemEnd,
        List<QuestTurnInResult> results)
    {
        var errands = quests.Slots.TavernErrands;

        for (var i = 0; i < QuestRules.QuestSlotCount; i++)
        {
            ref var rec = ref errands[i];

            if (rec.Header.Kind != QuestKind.Active || rec.Endpoints.TargetLocationId != currentLocationId)
                continue;

            var targetId = rec.Header.GoalReached ? (ushort)(rec.Endpoints.Giver & 0xFFFFu) : (ushort)(rec.Endpoints.Goal & 0xFFFFu);

            if (talker != targetId)
                continue;

            var stage = rec.Header.Stage;
            ushort textId;

            if (stage == QuestStage.FindRoundTrip && !rec.Header.GoalReached)
            {
                rec.Header.GoalReached = true;
                rec.Endpoints.TargetLocationId = rec.Endpoints.GiverLocationId;
                textId = QuestRules.TextStage1ReturnErrand;
                results.Add(new(true, true, i, stage, new(0, rec.Endpoints.BonusGold, 0), textId, true));
            }
            else if (stage is QuestStage.FindRoundTrip or QuestStage.Escort or QuestStage.FindOneWay || rec.Header.GoalReached)
            {
                var turnIn = CompleteSidequest(true, i, currentMinutes, cityData, fixQuestItemEnd);
                textId = turnIn.CompletionTextId;
                results.Add(turnIn);
            }
            else
                continue;

            EnqueueNegatedText(textId, true, i);
        }
    }

    private void AdvancePalaceSlots(
        byte currentLocationId,
        ushort talker,
        uint currentMinutes,
        CityDataTable? cityData,
        bool fixQuestItemEnd,
        List<QuestTurnInResult> results)
    {
        var palaceQuests = quests.Slots.PalaceQuests;

        for (var i = 0; i < QuestRules.QuestSlotCount; i++)
        {
            ref var rec = ref palaceQuests[i];

            if (rec.Header.Kind != QuestKind.Active || rec.Endpoints.TargetLocationId != currentLocationId)
                continue;

            var targetId = rec.Header.GoalReached ? (ushort)(rec.Endpoints.Giver & 0xFFFFu) : (ushort)(rec.Endpoints.Goal & 0xFFFFu);

            if (talker != targetId)
                continue;

            var stage = rec.Header.Stage;
            ushort textId;

            if (stage == QuestStage.FindRoundTrip && !rec.Header.GoalReached)
            {
                rec.Header.GoalReached = true;
                rec.Endpoints.TargetLocationId = rec.Endpoints.GiverLocationId;
                textId = QuestRules.TextStage1ReturnQuest;
                results.Add(new(true, false, i, stage, new(0, rec.Endpoints.BonusGold, 0), textId, true));
            }
            else if (stage is QuestStage.FindRoundTrip or QuestStage.Escort or QuestStage.FindOneWay || rec.Header.GoalReached)
            {
                var turnIn = CompleteSidequest(false, i, currentMinutes, cityData, fixQuestItemEnd);
                textId = turnIn.CompletionTextId;
                results.Add(turnIn);
            }
            else
                continue;

            EnqueueNegatedText(textId, false, i);
        }
    }

    private (QuestStage Stage, uint Reward, ushort Bonus) CompleteErrandSlot(int slotIndex, bool fixQuestItemEnd)
    {
        ref var rec = ref quests.Slots.TavernErrands[slotIndex];
        rec.Header.GoalReached = true;
        var stage = rec.Header.Stage;
        var reward = rec.Endpoints.RewardGold;
        var bonus = rec.Endpoints.BonusGold;
        player.Status.Gold += reward;

        if (stage is QuestStage.Escort or QuestStage.Fetch or QuestStage.Rescue)
            quests.Slots.FreeQuestItem(rec.Endpoints.ItemId, ref quests.ArtifactQuest, fixQuestItemEnd);

        rec.Header.Kind = QuestKind.Free;
        return (stage, reward, bonus);
    }

    private (QuestStage Stage, uint Reward, ushort Bonus) CompletePalaceSlot(int slotIndex, bool fixQuestItemEnd)
    {
        ref var rec = ref quests.Slots.PalaceQuests[slotIndex];
        rec.Header.GoalReached = true;
        var stage = rec.Header.Stage;
        var reward = rec.Endpoints.RewardGold;
        var bonus = rec.Endpoints.BonusGold;
        player.Status.Gold += reward;
        quests.Slots.LastCompletedPalaceQuest = rec;
        quests.Runtime.HasCompletedPalaceQuest = true;

        if (stage is QuestStage.Escort or QuestStage.Fetch or QuestStage.Rescue)
            quests.Slots.FreeQuestItem(rec.Endpoints.ItemId, ref quests.ArtifactQuest, fixQuestItemEnd);

        rec.Header.Kind = QuestKind.Free;
        return (stage, reward, bonus);
    }

    private void EnqueueNegatedText(ushort textId, bool isErrand, int slotIndex)
    {
        var negLow = (byte)(0 - (byte)(textId & 0xFF));
        var queuedWord = (ushort)((textId & 0xFF00) | negLow);
        quests.Slots.QuestQueue.Add(new(queuedWord, isErrand, slotIndex));
    }

    private static QuestTurnInResult FindFirstTurnIn(IReadOnlyList<QuestTurnInResult> all, bool isErrand)
    {
        for (var i = 0; i < all.Count; i++)
        {
            if (all[i].IsErrand == isErrand)
                return all[i];
        }

        return new(false, isErrand, -1, QuestStage.FindOneWay, default, 0, false);
    }
}
