namespace ArenaRE;

/// <summary>Quest talk queue dispatch, Palace offer queuing, and place transition cleanup.</summary>
[World]
public class WorldQuestTalkQueue(WorldQuests quests, WorldQuestDeadlines deadlines)
{
    /// <summary>Enqueues the first offered Palace quest and returns its slot index, or -1 if none.</summary>
    public int QueuePalaceQuestOffer()
    {
        var palaceQuests = quests.Slots.PalaceQuests;

        for (var i = 0; i < QuestRules.QuestSlotCount; i++)
        {
            if (palaceQuests[i].Header.Kind == QuestKind.Offered)
            {
                var textCode = (ushort)((ushort)palaceQuests[i].Header.Stage + QuestRules.TextPalaceOfferBase);
                EnqueueQuestText(textCode, false, i);
                return i;
            }
        }

        return -1;
    }

    /// <summary>Enqueues a quest talk entry onto the quest talk queue.</summary>
    public void EnqueueQuestText(ushort textWord, bool isErrand, int slotIndex) =>
        quests.Slots.QuestQueue.Add(new(textWord, isErrand, slotIndex));

    /// <summary>Pops and dispatches the next queued quest talk item using classic failed-stage lookup.</summary>
    public QuestTalkOutcome ProcessQueuedQuestTalk(
        ArenaAreaKind areaKind,
        int buildingKind,
        byte currentLocationId,
        bool isTavernKeeperTalk,
        bool? palaceIntroAccepted,
        out ushort? messageTextId,
        out QueuedQuestEntry? entry) =>
        ProcessQueuedQuestTalk(
            areaKind,
            buildingKind,
            currentLocationId,
            isTavernKeeperTalk,
            palaceIntroAccepted,
            out messageTextId,
            out entry,
            false);

    /// <summary>Pops and dispatches the next queued quest talk item (failed-quest scold, completion, or offer prompt).</summary>
    public QuestTalkOutcome ProcessQueuedQuestTalk(
        ArenaAreaKind areaKind,
        int buildingKind,
        byte currentLocationId,
        bool isTavernKeeperTalk,
        bool? palaceIntroAccepted,
        out ushort? messageTextId,
        out QueuedQuestEntry? entry,
        bool fixFailedStage)
    {
        messageTextId = null;
        entry = null;

        if (buildingKind == WorldGeography.BuildingKindPalace)
        {
            var failedSlot = quests.Slots.FindFailedQuestAt(QuestRules.WildcardStage, currentLocationId, fixFailedStage);

            if (failedSlot >= 0)
            {
                messageTextId = (ushort)((ushort)quests.Slots.PalaceQuests[failedSlot].Header.Stage + QuestRules.TextPalaceScoldBase);
                entry = new(messageTextId.Value, false, failedSlot);
                return QuestTalkOutcome.ScoldedFailedQuest;
            }
        }

        var queue = quests.Slots.QuestQueue;

        if (queue.Count == 0)
        {
            if (areaKind == ArenaAreaKind.Interior && buildingKind == WorldGeography.BuildingKindPalace)
            {
                messageTextId = QuestRules.TextPalaceQueueEmpty;
                return QuestTalkOutcome.QueueEmptyPalaceNotice;
            }

            return QuestTalkOutcome.QueueEmpty;
        }

        var popped = queue[^1];
        queue.RemoveAt(queue.Count - 1);
        entry = popped;
        return DispatchPoppedTalk(popped, areaKind, buildingKind, isTavernKeeperTalk, palaceIntroAccepted, out messageTextId);
    }

    /// <summary>Clears non-Active/non-Failed slots, expires old failed history, and zeroes aux counter.</summary>
    public ushort ClearPlaceQuests(uint currentMinutes) => ClearPlaceQuests(currentMinutes, false);

    /// <summary>Clears non-Active/non-Failed slots and forgets expired failed history entries.</summary>
    public ushort ClearPlaceQuests(uint currentMinutes, bool fixFailedStage)
    {
        var errands = quests.Slots.TavernErrands;
        var palaceQuests = quests.Slots.PalaceQuests;

        for (var i = 0; i < QuestRules.QuestSlotCount; i++)
        {
            if (errands[i].Header.Kind is not (QuestKind.Active or QuestKind.Failed))
                errands[i] = default;

            if (palaceQuests[i].Header.Kind is not (QuestKind.Active or QuestKind.Failed))
                palaceQuests[i] = default;
        }

        var forgotten = deadlines.ForgetExpiredFailedQuests(currentMinutes, fixFailedStage);
        quests.Slots.LastCompletedPalaceQuest.Header.Flags = 0;
        quests.Runtime.QuestAuxCounter = 0;
        return forgotten;
    }

    private static QuestTalkOutcome DispatchPoppedTalk(
        QueuedQuestEntry popped,
        ArenaAreaKind areaKind,
        int buildingKind,
        bool isTavernKeeperTalk,
        bool? palaceIntroAccepted,
        out ushort? messageTextId)
    {
        messageTextId = null;

        if ((sbyte)(popped.RawTextWord & 0xFF) < 0)
        {
            messageTextId = (byte)(0 - (byte)(popped.RawTextWord & 0xFF));
            return QuestTalkOutcome.ShowedMessage;
        }

        if (isTavernKeeperTalk || areaKind != ArenaAreaKind.Interior)
        {
            messageTextId = popped.RawTextWord;
            return QuestTalkOutcome.OfferAccepted;
        }

        if (buildingKind != WorldGeography.BuildingKindPalace)
            return QuestTalkOutcome.SkippedNonPalaceInterior;

        if (palaceIntroAccepted == false)
        {
            messageTextId = QuestRules.TextPalaceRefused;
            return QuestTalkOutcome.DeclinedPalacePrompt;
        }

        messageTextId = palaceIntroAccepted.HasValue ? popped.RawTextWord : QuestRules.PalaceOfferIntroTextId;
        return QuestTalkOutcome.OfferAccepted;
    }
}
