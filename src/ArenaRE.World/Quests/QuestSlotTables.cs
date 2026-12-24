namespace ArenaRE;

/// <summary>Playthrough-scoped Palace quest, Tavern errand, failed history, active face, and talk queue tables.</summary>
public class QuestSlotTables
{
    private readonly List<SideQuestEntry> sideQuests = [];
    private readonly PalaceQuestRecord[] palaceQuests = new PalaceQuestRecord[QuestRules.QuestSlotCount];
    private readonly TavernErrandRecord[] tavernErrands = new TavernErrandRecord[QuestRules.QuestSlotCount];
    private readonly FailedQuestHistoryEntry[] failedQuests = new FailedQuestHistoryEntry[QuestRules.FailedQuestSlotCount];
    private readonly byte[] activeFaces = new byte[QuestRules.ActiveFaceSlotCount];
    private readonly List<QueuedQuestEntry> questQueue = [];
    private PalaceQuestRecord lastCompletedPalaceQuest;
    private ushort lastQuestPlaceDay = ushort.MaxValue;
    private int lastFallbackErrandSlot = -1;

    /// <summary>Gets active radiant sidequests synchronized with Palace and Errand slots.</summary>
    public List<SideQuestEntry> SideQuests => sideQuests;

    /// <summary>Gets the 4 Palace radiant quest slots.</summary>
    public PalaceQuestRecord[] PalaceQuests => palaceQuests;

    /// <summary>Gets the 4 Tavern errand slots.</summary>
    public TavernErrandRecord[] TavernErrands => tavernErrands;

    /// <summary>Gets the 8 failed Palace quest history records.</summary>
    public FailedQuestHistoryEntry[] FailedQuests => failedQuests;

    /// <summary>Gets the 9 active quest NPC face/item slots (0xFF = free).</summary>
    public byte[] ActiveFaces => activeFaces;

    /// <summary>Gets the queued quest dialogue entries.</summary>
    public List<QueuedQuestEntry> QuestQueue => questQueue;

    /// <summary>Gets a mutable reference to the last completed Palace quest record.</summary>
    public ref PalaceQuestRecord LastCompletedPalaceQuest => ref lastCompletedPalaceQuest;

    /// <summary>Gets a mutable reference to the sky-day marker when city quests were last generated (0xFFFF = unset).</summary>
    public ref ushort LastQuestPlaceDay => ref lastQuestPlaceDay;

    /// <summary>Gets or sets the most recently referenced tavern errand slot for fallback text expansion (-1 = unset).</summary>
    public int LastFallbackErrandSlot
    {
        get => lastFallbackErrandSlot;
        set => lastFallbackErrandSlot = value;
    }

    /// <summary>Initializes empty quest tables with sentinel face slots.</summary>
    public QuestSlotTables() => Reset();

    /// <summary>Encodes a race, face variant, and sex into the classic active-face slot byte.</summary>
    public static byte EncodeFaceId(int raceIndex, int faceIndex, bool isFemale) =>
        (byte)(Math.Clamp(raceIndex * 10 + faceIndex, 0, 127) | (isFemale ? 0x80 : 0));

    /// <summary>Records the player's own portrait in slot 0 so companion rolls cannot duplicate it.</summary>
    public void SetPlayerFace(PlayerIdentity identity) =>
        activeFaces[0] = EncodeFaceId(identity.RaceIndex, identity.FaceIndex, identity.IsFemale);

    /// <summary>Resets all quest slots, failed history, active faces, and talk queues.</summary>
    public void Reset()
    {
        sideQuests.Clear();
        palaceQuests.AsSpan().Clear();
        tavernErrands.AsSpan().Clear();

        for (var i = 0; i < failedQuests.Length; i++)
            failedQuests[i] = new(FailedQuestHistoryEntry.EmptyStage, 0, 0);

        activeFaces.AsSpan().Fill(QuestRules.NoQuestItem);
        questQueue.Clear();
        lastCompletedPalaceQuest = default;
        lastQuestPlaceDay = ushort.MaxValue;
        lastFallbackErrandSlot = -1;
    }

    /// <summary>Finds the first free Palace quest slot, or -1 if all 4 slots are occupied.</summary>
    public int FindFreePalaceQuestSlot()
    {
        for (var i = 0; i < QuestRules.QuestSlotCount; i++)
        {
            if (palaceQuests[i].Header.Kind == QuestKind.Free)
                return i;
        }

        return -1;
    }

    /// <summary>Finds the first free Tavern errand slot, or -1 if all 4 slots are occupied.</summary>
    public int FindFreeTavernErrandSlot()
    {
        for (var i = 0; i < QuestRules.QuestSlotCount; i++)
        {
            if (tavernErrands[i].Header.Kind == QuestKind.Free)
                return i;
        }

        return -1;
    }

    /// <summary>Searches Palace quest slots for a failed quest originating at <paramref name="place"/>.</summary>
    public int FindFailedQuestAt(ushort stage, byte place, bool fixFailedStage)
    {
        var expectedStage = stage;

        for (var i = 0; i < QuestRules.QuestSlotCount; i++)
        {
            ref var rec = ref palaceQuests[i];

            if (rec.Endpoints.GiverLocationId == place && rec.Header.Kind == QuestKind.Failed)
            {
                var compareStage = fixFailedStage ? stage : expectedStage;
                var slotStage = (ushort)rec.Header.Stage;
                expectedStage = slotStage;

                if (compareStage == QuestRules.WildcardStage || slotStage == compareStage)
                    return i;
            }
        }

        return -1;
    }

    /// <summary>Frees an active quest face/item slot matching <paramref name="itemByte"/>.</summary>
    public void FreeQuestItem(byte itemByte, ref ArtifactQuestState artifactQuest, bool fixQuestItemEnd)
    {
        if (itemByte == QuestRules.NoQuestItem)
            return;

        var slot = 0;

        for (; slot < QuestRules.ActiveFaceSlotCount; slot++)
        {
            if (activeFaces[slot] == itemByte)
                break;
        }

        if (slot < QuestRules.ActiveFaceSlotCount)
            activeFaces[slot] = QuestRules.NoQuestItem;
        else if (!fixQuestItemEnd)
            artifactQuest.Step = QuestRules.NoQuestItem;
    }

    /// <summary>Ticks down active timed sidequests in <see cref="SideQuests"/> by <paramref name="hours"/> game hours.</summary>
    public void AdvanceHours(int hours)
    {
        if (hours <= 0)
            return;

        for (var i = sideQuests.Count - 1; i >= 0; i--)
        {
            var q = sideQuests[i];

            if (q.IsCompleted)
                continue;

            var rem = q.RemainingHours - hours;

            if (rem <= 0)
                sideQuests.RemoveAt(i);
            else sideQuests[i] = q with { RemainingHours = rem };
        }
    }

    /// <summary>Rebuilds the summary <see cref="SideQuests"/> list from active Palace and Tavern slots.</summary>
    public void SyncSideQuestsView(uint currentMinutes, CityDataTable? cityData)
    {
        sideQuests.Clear();

        for (var i = 0; i < QuestRules.QuestSlotCount; i++)
        {
            ref var rec = ref palaceQuests[i];

            if (rec.Header.Kind != QuestKind.Active)
                continue;

            var remHours = ComputeRemainingHours(rec.Header.DeadlineMinutes, currentMinutes);
            var giverPlace = QuestMapRules.ResolvePlaceDisplayName(cityData, rec.Endpoints.GiverLocationId);
            sideQuests.Add(new(
                i,
                giverPlace,
                $"Palace {rec.Header.Stage} quest from {giverPlace}",
                rec.Endpoints.TargetLocationId >> 5,
                rec.Endpoints.TargetLocationId,
                (int)Math.Min(rec.Endpoints.RewardGold, int.MaxValue),
                remHours,
                rec.Header.GoalReached));
        }

        for (var i = 0; i < QuestRules.QuestSlotCount; i++)
        {
            ref var rec = ref tavernErrands[i];

            if (rec.Header.Kind != QuestKind.Active)
                continue;

            var remHours = ComputeRemainingHours(rec.Header.DeadlineMinutes, currentMinutes);
            var giverPlace = QuestMapRules.ResolvePlaceDisplayName(cityData, rec.Endpoints.GiverLocationId);
            sideQuests.Add(new(
                QuestRules.QuestSlotCount + i,
                giverPlace,
                $"Tavern {rec.Header.Stage} errand in {giverPlace}",
                rec.Endpoints.TargetLocationId >> 5,
                rec.Endpoints.TargetLocationId,
                (int)Math.Min(rec.Endpoints.RewardGold, int.MaxValue),
                remHours,
                rec.Header.GoalReached));
        }
    }

    private static int ComputeRemainingHours(uint deadlineMinutes, uint currentMinutes) =>
        deadlineMinutes > currentMinutes ? (int)((deadlineMinutes - currentMinutes + 59u) / 60u) : 0;
}
