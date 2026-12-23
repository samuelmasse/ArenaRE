namespace ArenaRE;

/// <summary>Palace quest offer preparation, acceptance/refusal, combat yield/kill progress, and hostage rescue pickup.</summary>
[World]
public class WorldPalaceQuests(AppArenaContent content, WorldQuests quests, WorldQuestRolls rolls)
{
    private QuestCatalog Tables => content.Catalog.Tables.Domains.WorldDomain.Quests;

    /// <summary>Prepares an offered Palace quest for Yes/No presentation using classic deadline rules.</summary>
    public bool PreparePalaceQuestOffer(
        int slotIndex,
        int currentProvince,
        Vec2i currentWorldPos,
        byte playerLevel,
        int playerClassIndex,
        CityDataTable? cityData,
        string? expandedPersonDungeonName) =>
        PreparePalaceQuestOffer(
            slotIndex,
            currentProvince,
            currentWorldPos,
            playerLevel,
            playerClassIndex,
            cityData,
            expandedPersonDungeonName,
            false);

    /// <summary>Prepares an offered Palace quest for Yes/No presentation, reserving a pending dungeon for Person goals.</summary>
    public bool PreparePalaceQuestOffer(
        int slotIndex,
        int currentProvince,
        Vec2i currentWorldPos,
        byte playerLevel,
        int playerClassIndex,
        CityDataTable? cityData,
        string? expandedPersonDungeonName,
        bool fixOfferStage)
    {
        var startMinutes = 0u;

        if ((uint)slotIndex < QuestRules.QuestSlotCount)
            startMinutes = quests.Slots.PalaceQuests[slotIndex].Header.StartMinutes;

        return PreparePalaceQuestOffer(
            slotIndex,
            currentProvince,
            currentWorldPos,
            playerLevel,
            playerClassIndex,
            startMinutes,
            [],
            cityData,
            expandedPersonDungeonName,
            fixOfferStage);
    }

    /// <summary>Prepares an offered Palace quest for Yes/No presentation with regional-weather travel deadlines.</summary>
    public bool PreparePalaceQuestOffer(
        int slotIndex,
        int currentProvince,
        Vec2i currentWorldPos,
        byte playerLevel,
        int playerClassIndex,
        uint currentMinutes,
        ReadOnlySpan<byte> weatherByRegion,
        CityDataTable? cityData,
        string? expandedPersonDungeonName) =>
        PreparePalaceQuestOffer(
            slotIndex,
            currentProvince,
            currentWorldPos,
            playerLevel,
            playerClassIndex,
            currentMinutes,
            weatherByRegion,
            cityData,
            expandedPersonDungeonName,
            false);

    /// <summary>Prepares an offered Palace quest for Yes/No presentation with exact regional-weather travel deadlines.</summary>
    public bool PreparePalaceQuestOffer(
        int slotIndex,
        int currentProvince,
        Vec2i currentWorldPos,
        byte playerLevel,
        int playerClassIndex,
        uint currentMinutes,
        ReadOnlySpan<byte> weatherByRegion,
        CityDataTable? cityData,
        string? expandedPersonDungeonName,
        bool fixOfferStage)
    {
        if ((uint)slotIndex >= QuestRules.QuestSlotCount)
            return false;

        ref var rec = ref quests.Slots.PalaceQuests[slotIndex];

        if (rec.Header.Kind != QuestKind.Offered)
            return false;

        quests.Runtime.PendingDungeonIndex = null;

        if (rec.Header.GoalKind != QuestGoalKind.Person)
            return true;

        var dungeonName = string.IsNullOrEmpty(expandedPersonDungeonName) ? quests.Runtime.TargetAreaName : expandedPersonDungeonName;
        quests.Runtime.TargetAreaName = dungeonName;

        if (cityData == null)
            return true;

        var picked = rolls.PickAndRevealDungeonEntry(cityData, currentProvince, 1, 0, dungeonName);
        quests.Runtime.PendingDungeonIndex = picked.DungeonLocalIndex;
        ApplyDungeonOfferDeadline(
            ref rec,
            cityData,
            currentProvince,
            currentWorldPos,
            picked.Position,
            currentMinutes,
            weatherByRegion,
            playerClassIndex,
            playerLevel,
            dungeonName,
            fixOfferStage);
        return true;
    }

    /// <summary>Accepts an offered Palace quest using classic deadline rules.</summary>
    public QuestOfferOutcome AcceptPalaceQuest(
        int slotIndex,
        int currentProvince,
        Vec2i currentWorldPos,
        byte playerLevel,
        int playerClassIndex,
        uint currentMinutes,
        CityDataTable? cityData,
        string? expandedPersonDungeonName,
        out CityDataTable? updatedCityData,
        out ushort acceptTextId,
        out ushort logTextId) =>
        AcceptPalaceQuest(
            slotIndex,
            currentProvince,
            currentWorldPos,
            playerLevel,
            playerClassIndex,
            currentMinutes,
            [],
            cityData,
            expandedPersonDungeonName,
            out updatedCityData,
            out acceptTextId,
            out logTextId,
            false);

    /// <summary>Accepts an offered Palace quest, revealing any Person dungeon and reserving Escort faces.</summary>
    public QuestOfferOutcome AcceptPalaceQuest(
        int slotIndex,
        int currentProvince,
        Vec2i currentWorldPos,
        byte playerLevel,
        int playerClassIndex,
        uint currentMinutes,
        CityDataTable? cityData,
        string? expandedPersonDungeonName,
        out CityDataTable? updatedCityData,
        out ushort acceptTextId,
        out ushort logTextId,
        bool fixOfferStage) =>
        AcceptPalaceQuest(
            slotIndex,
            currentProvince,
            currentWorldPos,
            playerLevel,
            playerClassIndex,
            currentMinutes,
            [],
            cityData,
            expandedPersonDungeonName,
            out updatedCityData,
            out acceptTextId,
            out logTextId,
            fixOfferStage);

    /// <summary>Accepts an offered Palace quest with regional-weather travel deadlines.</summary>
    public QuestOfferOutcome AcceptPalaceQuest(
        int slotIndex,
        int currentProvince,
        Vec2i currentWorldPos,
        byte playerLevel,
        int playerClassIndex,
        uint currentMinutes,
        ReadOnlySpan<byte> weatherByRegion,
        CityDataTable? cityData,
        string? expandedPersonDungeonName,
        out CityDataTable? updatedCityData,
        out ushort acceptTextId,
        out ushort logTextId) =>
        AcceptPalaceQuest(
            slotIndex,
            currentProvince,
            currentWorldPos,
            playerLevel,
            playerClassIndex,
            currentMinutes,
            weatherByRegion,
            cityData,
            expandedPersonDungeonName,
            out updatedCityData,
            out acceptTextId,
            out logTextId,
            false);

    /// <summary>Accepts an offered Palace quest, revealing any Person dungeon with exact regional-weather deadlines.</summary>
    public QuestOfferOutcome AcceptPalaceQuest(
        int slotIndex,
        int currentProvince,
        Vec2i currentWorldPos,
        byte playerLevel,
        int playerClassIndex,
        uint currentMinutes,
        ReadOnlySpan<byte> weatherByRegion,
        CityDataTable? cityData,
        string? expandedPersonDungeonName,
        out CityDataTable? updatedCityData,
        out ushort acceptTextId,
        out ushort logTextId,
        bool fixOfferStage)
    {
        updatedCityData = cityData;
        acceptTextId = QuestRules.TextAcceptQuest;
        logTextId = 0;

        if ((uint)slotIndex >= QuestRules.QuestSlotCount)
            return QuestOfferOutcome.Faulted;

        ref var rec = ref quests.Slots.PalaceQuests[slotIndex];

        if (rec.Header.Kind != QuestKind.Offered)
            return QuestOfferOutcome.Faulted;

        if (rec.Header.Stage == QuestStage.Escort && !TryReserveEscortFace(ref rec, currentProvince))
            return QuestOfferOutcome.Faulted;

        if (rec.Header.GoalKind == QuestGoalKind.Person)
        {
            RevealPersonDungeonOnAccept(
                ref rec,
                currentProvince,
                currentWorldPos,
                playerLevel,
                playerClassIndex,
                currentMinutes,
                weatherByRegion,
                cityData,
                expandedPersonDungeonName,
                fixOfferStage,
                out updatedCityData);
            acceptTextId = QuestRules.TextAcceptDungeon;
        }

        rec.Header.Kind = QuestKind.Active;
        logTextId = (ushort)((ushort)rec.Header.Stage + QuestRules.TextQuestLogBase);
        quests.Slots.SyncSideQuestsView(currentMinutes, updatedCityData);
        return QuestOfferOutcome.Accepted;
    }

    /// <summary>Declines an offered Palace quest, freeing the slot and returning the refusal text ID.</summary>
    public QuestOfferOutcome DeclinePalaceQuest(int slotIndex, bool inPalace, out ushort refusalTextId)
    {
        refusalTextId = inPalace ? QuestRules.TextPalaceRefused : QuestRules.TextNonPalaceRefused;
        quests.Runtime.PendingDungeonIndex = null;

        if ((uint)slotIndex >= QuestRules.QuestSlotCount)
            return QuestOfferOutcome.Faulted;

        quests.Slots.PalaceQuests[slotIndex].Header.Kind = QuestKind.Free;
        return QuestOfferOutcome.Declined;
    }

    /// <summary>Checks Stage 4 Fetch quest progress when a combat quest target NPC yields below half HP.</summary>
    public QuestProgressResult CheckPalaceQuestProgressOnNpcYield(
        byte npcClassIndex,
        short npcHp,
        short npcMaxHp,
        byte questItemBaseRace) =>
        CheckPalaceQuestProgressOnNpcYield(npcClassIndex, npcHp, npcMaxHp, questItemBaseRace, true);

    /// <summary>Checks Stage 4 Fetch quest progress when a combat NPC drops below half HP.</summary>
    public QuestProgressResult CheckPalaceQuestProgressOnNpcYield(
        byte npcClassIndex,
        short npcHp,
        short npcMaxHp,
        byte questItemBaseRace,
        bool isQuestTargetCombat)
    {
        if (!isQuestTargetCombat || (short)(npcMaxHp >> 1) <= npcHp)
            return new(false, -1, QuestStage.Fetch, QuestRules.NoQuestItem, null);

        var classKey = (byte)((npcClassIndex & 0x1F) + QuestRules.QuestItemIdBase);
        var slot = FindFirstActivePalaceQuestForStageAndField(QuestStage.Fetch, r => r.Detail.TargetClass == classKey);

        if (slot < 0)
            return new(false, -1, QuestStage.Fetch, QuestRules.NoQuestItem, null);

        var face = rolls.RollNpcFace(questItemBaseRace);

        if (!face.HasValue || face.Value.FreeSlot >= QuestRules.ActiveFaceSlotCount)
            return new(false, -1, QuestStage.Fetch, QuestRules.NoQuestItem, null);

        quests.Slots.ActiveFaces[face.Value.FreeSlot] = face.Value.FaceId;
        quests.Slots.PalaceQuests[slot].Endpoints.ItemId = face.Value.FaceId;
        quests.Slots.PalaceQuests[slot].Header.GoalReached = true;
        return new(true, slot, QuestStage.Fetch, face.Value.FaceId, null);
    }

    /// <summary>Checks Stage 6 Guard quest progress when killing a combat quest target monster.</summary>
    public QuestProgressResult CheckPalaceQuestProgressOnCreatureKill(byte creatureRaceType) =>
        CheckPalaceQuestProgressOnCreatureKill(creatureRaceType, true);

    /// <summary>Checks Stage 6 Guard quest progress when killing a monster matching <see cref="PalaceQuestDetail.MonsterType"/>.</summary>
    public QuestProgressResult CheckPalaceQuestProgressOnCreatureKill(byte creatureRaceType, bool isQuestTargetCombat)
    {
        if (!isQuestTargetCombat)
            return new(false, -1, QuestStage.Guard, QuestRules.NoQuestItem, null);

        var slot = FindFirstActivePalaceQuestForStageAndField(QuestStage.Guard, r => r.Detail.MonsterType == creatureRaceType);

        if (slot < 0)
            return new(false, -1, QuestStage.Guard, QuestRules.NoQuestItem, null);

        quests.Slots.PalaceQuests[slot].Header.GoalReached = true;
        return new(true, slot, QuestStage.Guard, QuestRules.NoQuestItem, null);
    }

    /// <summary>Executes Stage 5 Rescue hostage pickup inside the quest dungeon.</summary>
    public QuestProgressResult TakeQuestItem(int currentProvince, byte currentLocalLocationId)
    {
        var curLocal = (byte)(currentLocalLocationId & 0x1F);
        var matchedSlot = FindMatchingRescueSlot(curLocal);

        if (matchedSlot < 0)
            return new(false, -1, QuestStage.Rescue, QuestRules.NoQuestItem, null);

        var face = rolls.RollNpcFace((ushort)currentProvince);

        if (!face.HasValue || face.Value.FreeSlot >= QuestRules.ActiveFaceSlotCount)
            return new(false, matchedSlot, QuestStage.Rescue, QuestRules.NoQuestItem, null);

        ref var rec = ref quests.Slots.PalaceQuests[matchedSlot];
        var faceByte = rec.PersonSex != 0 ? (byte)(face.Value.FaceId | 0x80) : face.Value.FaceId;
        quests.Slots.ActiveFaces[face.Value.FreeSlot] = faceByte;
        rec.Endpoints.ItemId = faceByte;
        rec.Header.GoalReached = true;
        return new(true, matchedSlot, QuestStage.Rescue, faceByte, Tables.Assets.TakeQuestItemFormat);
    }

    private bool TryReserveEscortFace(ref PalaceQuestRecord rec, int currentProvince)
    {
        var face = rolls.RollNpcFace((ushort)currentProvince);

        if (!face.HasValue || face.Value.FreeSlot >= QuestRules.ActiveFaceSlotCount)
            return false;

        var itemByte = rec.PersonSex != 0 ? (byte)(face.Value.FaceId | 0x80) : face.Value.FaceId;
        quests.Slots.ActiveFaces[face.Value.FreeSlot] = itemByte;
        rec.Endpoints.ItemId = itemByte;
        return true;
    }

    private void RevealPersonDungeonOnAccept(
        ref PalaceQuestRecord rec,
        int currentProvince,
        Vec2i currentWorldPos,
        byte playerLevel,
        int playerClassIndex,
        uint currentMinutes,
        ReadOnlySpan<byte> weatherByRegion,
        CityDataTable? cityData,
        string? expandedPersonDungeonName,
        bool fixOfferStage,
        out CityDataTable? updatedCityData)
    {
        updatedCityData = cityData;
        var dungeonName = string.IsNullOrEmpty(expandedPersonDungeonName) ? quests.Runtime.TargetAreaName : expandedPersonDungeonName;
        quests.Runtime.TargetAreaName = dungeonName;

        if (cityData == null)
            return;

        int dungeonLocal;
        CityDataTable baseCityData;

        if (quests.Runtime.PendingDungeonIndex.HasValue)
        {
            dungeonLocal = quests.Runtime.PendingDungeonIndex.Value;
            baseCityData = cityData;
        }
        else
        {
            var picked = rolls.PickAndRevealDungeonEntry(cityData, currentProvince, 1, 0, dungeonName);
            dungeonLocal = picked.DungeonLocalIndex;
            baseCityData = picked.UpdatedCityData;
            ApplyDungeonOfferDeadline(
                ref rec,
                cityData,
                currentProvince,
                currentWorldPos,
                picked.Position,
                currentMinutes,
                weatherByRegion,
                playerClassIndex,
                playerLevel,
                dungeonName,
                fixOfferStage);
        }

        var reserved = rolls.PickAndRevealDungeonEntry(baseCityData, currentProvince, 4, dungeonLocal, dungeonName);
        updatedCityData = reserved.UpdatedCityData;
        rec.Endpoints.Goal = (uint)reserved.DungeonLocalIndex;
        quests.Runtime.PendingDungeonIndex = null;
    }

    private int FindMatchingRescueSlot(byte curLocal)
    {
        var palaceQuests = quests.Slots.PalaceQuests;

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

    private int FindFirstActivePalaceQuestForStageAndField(QuestStage stage, Func<PalaceQuestRecord, bool> predicate)
    {
        var palaceQuests = quests.Slots.PalaceQuests;

        for (var i = 0; i < QuestRules.QuestSlotCount; i++)
        {
            ref var rec = ref palaceQuests[i];

            if (rec.Header.Kind == QuestKind.Active && rec.Header.Stage == stage)
                return predicate(rec) ? i : -1;
        }

        return -1;
    }

    private void ApplyDungeonOfferDeadline(
        ref PalaceQuestRecord rec,
        CityDataTable? cityData,
        int currentProvince,
        Vec2i currentWorldPos,
        Vec2i dungeonPos,
        uint currentMinutes,
        ReadOnlySpan<byte> weatherByRegion,
        int playerClassIndex,
        byte playerLevel,
        string? dungeonName,
        bool fixOfferStage)
    {
        ushort days;

        if (cityData != null && content.IsLoaded)
        {
            byte[] terrainRaw = content.Archive.TryReadAllBytes("TERRAIN.IMG", out var raw) ? raw : [];
            var route = WorldTravelRouteRules.ComputeExactTravelDays(
                cityData,
                terrainRaw,
                weatherByRegion,
                currentMinutes,
                currentProvince,
                currentWorldPos.X,
                currentWorldPos.Y,
                currentProvince,
                dungeonPos.X,
                dungeonPos.Y,
                (byte)playerClassIndex,
                playerLevel,
                content.Catalog.Tables,
                false,
                false);
            days = route.Days;
        }
        else days = (ushort)MainQuestCatalog.ComputeTravelDays(currentWorldPos, dungeonPos, playerClassIndex, playerLevel);

        if (ShouldDoubleDungeonOfferDays(rec.Header.Stage, dungeonName, fixOfferStage))
            days = (ushort)(days + days);

        var totalDays = (ushort)(playerLevel + 1 + days);
        rec.Header.DeadlineMinutes = rec.Header.StartMinutes + QuestTableRules.DaysToMinutes(totalDays);
    }

    private static bool ShouldDoubleDungeonOfferDays(QuestStage actualStage, string? dungeonName, bool fixOfferStage)
    {
        if (fixOfferStage)
            return actualStage != QuestStage.Guard;

        var observedStage = dungeonName != null && dungeonName.Length > 5 ? ((byte)dungeonName[5] & 0x0E) >> 1 : 0;
        return observedStage != (int)QuestStage.Guard;
    }
}
