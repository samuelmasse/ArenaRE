namespace ArenaRE;

/// <summary>Maps playthrough quest tables to and from exact binary DOS SAVEENGN quest blocks.</summary>
public static class WorldSaveQuestMapper
{
    private const int MainQuestBytes = 11;
    private const int ArtifactQuestBytes = 19;
    private const int TavernErrandBytes = 41;
    private const int PalaceQuestBytes = 52;
    private const int FailedQuestEntryBytes = 6;
    private const int ActiveFaceBytes = 9;
    private const byte StaffPiecesCompletedSentinel = 9;

    /// <summary>Serializes Main Quest, Artifact Quest, Palace/Tavern slots, failed history, and active faces.</summary>
    public static DosSaveRawQuests BuildRawQuests(WorldQuests quests, WorldPlayer player, ushort savedActiveQuestPtr)
    {
        var mqBytes = new byte[MainQuestBytes];
        var mq = quests.MainQuest;

        if (quests.GameCompleted)
            mq.Stage = StaffPiecesCompletedSentinel;
        else if (mq.Stage < quests.StaffPiecesCollected)
            mq.Stage = (byte)Math.Clamp(quests.StaffPiecesCollected, 0, WorldQuests.TotalStaffPieces);

        WorldQuestCodec.WriteMainQuest(in mq, mqBytes);

        var aqBytes = new byte[ArtifactQuestBytes];
        WorldQuestCodec.WriteArtifactQuest(in quests.ArtifactQuest, aqBytes);

        var errandsBytes = new byte[QuestRules.QuestSlotCount * TavernErrandBytes];

        for (var i = 0; i < QuestRules.QuestSlotCount; i++)
        {
            var slice = errandsBytes.AsSpan(i * TavernErrandBytes, TavernErrandBytes);
            WorldQuestCodec.WriteTavernErrand(in quests.Slots.TavernErrands[i], slice);
        }

        var palaceBytes = new byte[QuestRules.QuestSlotCount * PalaceQuestBytes];

        for (var i = 0; i < QuestRules.QuestSlotCount; i++)
            WorldQuestCodec.WritePalaceQuest(in quests.Slots.PalaceQuests[i], palaceBytes.AsSpan(i * PalaceQuestBytes, PalaceQuestBytes));

        var failedBytes = BuildFailedQuestsBytes(quests.Slots.FailedQuests);
        var facesBytes = BuildActiveFacesBytes(quests.Slots.ActiveFaces, player);
        var activePtr = savedActiveQuestPtr != 0 ? savedActiveQuestPtr : DosSaveRawQuests.DefaultActiveQuestPtr;
        return new(mqBytes, aqBytes, errandsBytes, palaceBytes, failedBytes, facesBytes, activePtr);
    }

    /// <summary>Restores Main Quest, Artifact Quest, Palace/Tavern slots, failed history, active faces, and escape state.</summary>
    public static void ApplyQuests(
        DosSaveQuestData summary,
        DosSaveRawQuests raw,
        WorldQuests quests,
        WorldClock clock,
        CityDataTable? cityData,
        WorldSavedLevelExtras extras)
    {
        quests.Reset();
        quests.EscapedStartDungeon = !summary.StartDungeonActive;
        extras.SavedActiveQuestPtr = raw.ActiveQuestPtr;

        if (raw.MainQuest11 is { Length: >= MainQuestBytes })
        {
            quests.MainQuest = WorldQuestCodec.ReadMainQuest(raw.MainQuest11);
            SyncStaffProgressFromMainQuest(quests, quests.MainQuest.Stage);
        }
        else SyncStaffProgressFromMainQuest(quests, summary.StaffPieces);

        if (raw.ArtifactQuest19 is { Length: >= ArtifactQuestBytes })
            quests.ArtifactQuest = WorldQuestCodec.ReadArtifactQuest(raw.ArtifactQuest19);

        ApplySlotTables(raw, quests);
        quests.Slots.SyncSideQuestsView(clock.TotalMinutes, cityData);
    }

    private static void SyncStaffProgressFromMainQuest(WorldQuests quests, byte stage)
    {
        if (stage >= StaffPiecesCompletedSentinel)
        {
            quests.GameCompleted = true;

            for (var i = 0; i < WorldQuests.TotalStaffPieces; i++)
                quests.CollectStaffPiece(i);

            return;
        }

        var count = Math.Min((int)stage, WorldQuests.TotalStaffPieces);

        for (var i = 0; i < count; i++)
            quests.CollectStaffPiece(i);
    }

    private static void ApplySlotTables(DosSaveRawQuests raw, WorldQuests quests)
    {
        if (raw.TavernErrands164 is { Length: >= QuestRules.QuestSlotCount * TavernErrandBytes })
        {
            for (var i = 0; i < QuestRules.QuestSlotCount; i++)
            {
                quests.Slots.TavernErrands[i] = WorldQuestCodec.ReadTavernErrand(
                    raw.TavernErrands164.AsSpan(i * TavernErrandBytes, TavernErrandBytes));
            }
        }

        if (raw.PalaceQuests208 is { Length: >= QuestRules.QuestSlotCount * PalaceQuestBytes })
        {
            for (var i = 0; i < QuestRules.QuestSlotCount; i++)
            {
                quests.Slots.PalaceQuests[i] = WorldQuestCodec.ReadPalaceQuest(
                    raw.PalaceQuests208.AsSpan(i * PalaceQuestBytes, PalaceQuestBytes));
            }
        }

        if (raw.FailedQuests48 is { Length: >= QuestRules.FailedQuestSlotCount * FailedQuestEntryBytes })
        {
            for (var i = 0; i < QuestRules.FailedQuestSlotCount; i++)
            {
                var src = raw.FailedQuests48.AsSpan(i * FailedQuestEntryBytes, FailedQuestEntryBytes);
                quests.Slots.FailedQuests[i] = new(src[0], src[1], BinaryPrimitives.ReadUInt32LittleEndian(src.Slice(2, 4)));
            }
        }

        if (raw.ActiveFaces9 is { Length: >= ActiveFaceBytes })
            raw.ActiveFaces9.AsSpan(0, ActiveFaceBytes).CopyTo(quests.Slots.ActiveFaces);
    }

    private static byte[] BuildFailedQuestsBytes(FailedQuestHistoryEntry[] entries)
    {
        var dst = new byte[QuestRules.FailedQuestSlotCount * FailedQuestEntryBytes];
        dst.AsSpan().Fill(0xFF);

        for (var i = 0; i < QuestRules.FailedQuestSlotCount && i < entries.Length; i++)
        {
            var e = entries[i];

            if (e.Stage == FailedQuestHistoryEntry.EmptyStage)
                continue;

            var slice = dst.AsSpan(i * FailedQuestEntryBytes, FailedQuestEntryBytes);
            slice[0] = e.Stage;
            slice[1] = e.Place;
            BinaryPrimitives.WriteUInt32LittleEndian(slice.Slice(2, 4), e.ExpireMinutes);
        }

        return dst;
    }

    private static byte[] BuildActiveFacesBytes(byte[] activeFaces, WorldPlayer player)
    {
        var dst = new byte[ActiveFaceBytes];
        dst.AsSpan().Fill(QuestRules.NoQuestItem);

        var anyAssigned = false;

        for (var i = 0; i < ActiveFaceBytes && i < activeFaces.Length; i++)
        {
            dst[i] = activeFaces[i];

            if (activeFaces[i] != QuestRules.NoQuestItem)
                anyAssigned = true;
        }

        if (!anyAssigned)
        {
            dst[0] = QuestSlotTables.EncodeFaceId(
                player.Identity.RaceIndex, player.Identity.FaceIndex, player.Identity.IsFemale);
        }

        return dst;
    }
}
