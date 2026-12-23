namespace ArenaRE;

/// <summary>Pure record initialization, stage/goal table selection, and slot matching rules for Palace quests.</summary>
public static class PalaceQuestSelectionRules
{
    /// <summary>Initializes an offered Palace quest slot with default giver, seed, and provisional target location.</summary>
    public static void InitializeBlankRecord(
        ref PalaceQuestRecord rec,
        int province,
        byte locationId,
        uint locationSeed,
        uint startNoon,
        uint word0)
    {
        rec = default;
        rec.Header.Word0 = word0;
        rec.Header.Flags = (ushort)((ushort)QuestKind.Offered << 6);
        rec.Header.StartMinutes = startNoon;
        rec.Header.QuestSeed = locationSeed;
        rec.Endpoints.ItemId = QuestRules.NoQuestItem;
        rec.Endpoints.GiverLocationId = locationId;
        var provinceBits = (byte)((province & 0x07) << 5);
        rec.Endpoints.TargetLocationId = (byte)(((byte)(locationId + 1) & 0x1F) | provinceBits);
        rec.Endpoints.Giver = PalaceQuestRecord.PalaceGiverDword;
    }

    /// <summary>Maps a rolled Palace quest sort index (0..6, excluding 2) to its <see cref="QuestStage"/>.</summary>
    public static QuestStage MapPalaceSortIndexToStage(int sortIndex) => sortIndex switch
    {
        0 => QuestStage.FindOneWay,
        1 => QuestStage.FindRoundTrip,
        3 => QuestStage.Escort,
        4 => QuestStage.Fetch,
        5 => QuestStage.Rescue,
        _ => QuestStage.Guard,
    };

    /// <summary>Resolves a rolled goal index (0..24) against the classic weighted goal threshold table.</summary>
    public static QuestGoalKind LookupGoalKind(byte goalRoll, ReadOnlySpan<byte> goalTable)
    {
        var pairIdx = 0;

        for (var i = 0; i + 1 < goalTable.Length; i += 2)
        {
            pairIdx = i;

            if (goalRoll <= goalTable[i])
                break;
        }

        return (QuestGoalKind)goalTable[pairIdx + 1];
    }

    /// <summary>Selects the target building directory list and store exclusion mode for <paramref name="goalKind"/>.</summary>
    public static bool TryResolveBuildingGoalList(
        QuestGoalKind goalKind,
        CityBuildingDirectory dir,
        QuestCatalog tables,
        out IReadOnlyList<uint> list,
        out bool filterExcluded)
    {
        filterExcluded = false;

        switch (goalKind)
        {
            case QuestGoalKind.Tavern:
                list = dir.Taverns;
                return list.Count > 0;
            case QuestGoalKind.Temple:
                list = dir.Temples;
                return list.Count > 0;
            case QuestGoalKind.EquipmentStore:
                list = dir.Stores;
                filterExcluded = HasNonExcludedStore(list, tables);
                return list.Count > 0;
            default:
                list = [];
                return false;
        }
    }

    /// <summary>Finds the first active Rescue quest matching <paramref name="curLocal"/> and marks its goal reached.</summary>
    public static int FindMatchingRescueSlot(PalaceQuestRecord[] palaceQuests, byte curLocal)
    {
        for (var i = 0; i < QuestRules.QuestSlotCount; i++)
        {
            ref var rec = ref palaceQuests[i];

            if (rec.Header.Stage == QuestStage.Rescue
                && rec.Header.Kind == QuestKind.Active
                && (byte)(rec.Endpoints.Goal & 0xFFu) == curLocal)
            {
                rec.Header.GoalReached = true;
                return i;
            }
        }

        return -1;
    }

    /// <summary>Checks the first active Palace quest of <paramref name="stage"/> against <paramref name="predicate"/>.</summary>
    public static int FindFirstActiveSlotForStage(
        PalaceQuestRecord[] palaceQuests,
        QuestStage stage,
        Func<PalaceQuestRecord, bool> predicate)
    {
        for (var i = 0; i < QuestRules.QuestSlotCount; i++)
        {
            ref var rec = ref palaceQuests[i];

            if (rec.Header.Kind == QuestKind.Active && rec.Header.Stage == stage)
                return predicate(rec) ? i : -1;
        }

        return -1;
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
}
