namespace ArenaRE;

/// <summary>Main Quest Staff of Chaos dream triggers, rumor hints, contact NPC state machine, and Emperor finale flow.</summary>
[World]
public class WorldMainQuestFlow(
    AppArenaContent content,
    ArenaRng rng,
    WorldPlayer player,
    WorldQuests quests,
    WorldSessionState state)
{
    private QuestCatalog Tables => content.Catalog.Tables.Domains.WorldDomain.Quests;

    /// <summary>Checks whether resting triggers Ria Silmane's opening or Staff piece dream.</summary>
    public RestDreamTriggerResult CheckStartStaffPieceOnRest()
    {
        ref var mq = ref quests.MainQuest;

        if (mq.Stage >= QuestRules.TotalStaffPieces)
            return new(false, null, null, QuestRules.OpeningDreamColor, QuestRules.StaffDreamColor);

        if (!mq.Active)
        {
            if (player.Identity.Level < 1)
                return new(false, null, null, QuestRules.OpeningDreamColor, QuestRules.StaffDreamColor);

            mq.Active = true;
            mq.Spoken = false;
            mq.DreamShown = false;
        }

        if (mq.DreamShown)
            return new(false, null, null, QuestRules.OpeningDreamColor, QuestRules.StaffDreamColor);

        var openingId = player.Identity.Level == 1 && mq.Stage == 0 ? MainQuestCatalog.OpeningDreamTextId : (ushort?)null;
        var staffDreamId = MainQuestCatalog.GetStaffDreamTextId(mq.Stage);
        return new(true, openingId, staffDreamId, QuestRules.OpeningDreamColor, QuestRules.StaffDreamColor);
    }

    /// <summary>Returns Jagar Tharn's milestone warning text ID for current collected pieces, or null at 0 pieces.</summary>
    public ushort? GetCurrentJagarWarningTextId() =>
        MainQuestCatalog.GetJagarWarningTextId(quests.MainQuest.Stage);

    /// <summary>Evaluates Main Quest rumor hints when asking an NPC outside the contact building.</summary>
    public MainQuestContactResult TryGetMainQuestRumorHint(
        byte playerLevel,
        int currentProvince,
        string currentLocationName,
        bool isOutdoors)
    {
        ref readonly var mq = ref quests.MainQuest;

        if (!mq.Active || mq.Stage >= QuestRules.TotalStaffPieces)
            return new(MainQuestContactOutcome.NotRelevant, null, null, default, null, false, mq.Stage);

        var tables = Tables;
        var stage = (int)mq.Stage;
        var targetProvince = tables.Main.MainQuestProvinces[stage];

        if (currentProvince != targetProvince)
        {
            return isOutdoors
                ? new(MainQuestContactOutcome.HintShown, QuestRules.TextMainQuestWrongProvince, null, default, null, false, stage)
                : new(MainQuestContactOutcome.NotRelevant, null, null, default, null, false, stage);
        }

        var targetTown = QuestMapRules.ResolveMainQuestTownName(stage, tables);
        var inTargetTown = !string.IsNullOrEmpty(targetTown)
            && string.Equals(currentLocationName, targetTown, StringComparison.OrdinalIgnoreCase);
        var chance = QuestTableRules.RollMainQuestHintChance(rng, playerLevel);

        if (!inTargetTown)
        {
            var textId = chance.Succeeded ? QuestRules.TextMainQuestWrongTown : QuestRules.TextMainQuestWrongProvince;
            return new(MainQuestContactOutcome.HintShown, textId, null, default, null, false, stage);
        }

        var buildingTextId = chance.Succeeded
            ? (ushort)(QuestRules.TextMainQuestRightTownBase + stage)
            : QuestRules.TextMainQuestWrongProvince;
        return new(MainQuestContactOutcome.HintShown, buildingTextId, null, default, null, false, stage);
    }

    /// <summary>Checks whether the current building matches the active Main Quest stage's contact building.</summary>
    public bool IsAtMainQuestContact(int currentProvince, string currentLocationName, int buildingKind) =>
        IsAtMainQuestContact(currentProvince, currentLocationName, buildingKind, null);

    /// <summary>Checks whether the current building (and temple name if applicable) matches the active Main Quest contact.</summary>
    public bool IsAtMainQuestContact(
        int currentProvince,
        string currentLocationName,
        int buildingKind,
        string? activeBuildingName)
    {
        ref readonly var mq = ref quests.MainQuest;

        if (!mq.Active || mq.Stage >= QuestRules.TotalStaffPieces)
            return false;

        var tables = Tables;
        var stage = (int)mq.Stage;

        if (currentProvince != tables.Main.MainQuestProvinces[stage])
            return false;

        var targetTown = QuestMapRules.ResolveMainQuestTownName(stage, tables);

        if (!string.IsNullOrEmpty(targetTown)
            && !string.Equals(currentLocationName, targetTown, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return MatchesContactBuilding(tables, stage, buildingKind, activeBuildingName);
    }

    /// <summary>Runs the Main Quest contact NPC dialogue state machine, prompting Yes/No when required.</summary>
    public MainQuestContactResult HandleMainQuestPersonMet(
        int buildingKind,
        CityDataTable? cityData,
        out CityDataTable? updatedCityData) =>
        HandleMainQuestPersonMetCore(buildingKind, cityData, out updatedCityData, null);

    /// <summary>Runs the Main Quest contact NPC dialogue state machine with a pre-selected Yes/No choice.</summary>
    public MainQuestContactResult HandleMainQuestPersonMet(
        int buildingKind,
        CityDataTable? cityData,
        out CityDataTable? updatedCityData,
        int offerChoice) =>
        HandleMainQuestPersonMetCore(buildingKind, cityData, out updatedCityData, offerChoice);

    /// <summary>Completes the Yes/No decision for a Main Quest contact's Part 1 clue offer.</summary>
    public MainQuestContactResult ResolveMainQuestOfferDecision(
        bool accepted,
        CityDataTable? cityData,
        out CityDataTable? updatedCityData)
    {
        updatedCityData = cityData;
        var tables = Tables;
        ref var mq = ref quests.MainQuest;
        var stage = Math.Clamp((int)mq.Stage, 0, QuestRules.TotalStaffPieces - 1);
        var province = (int)tables.Main.MainQuestProvinces[stage];
        var baseText = MainQuestCatalog.MainQuestStageTextBase(stage);
        mq.Spoken = true;

        if (!accepted)
        {
            mq.Accepted = false;
            return new(MainQuestContactOutcome.Part1Declined, (ushort)(baseText + 2), null, default, null, false, stage);
        }

        var acceptLog = MainQuestCatalog.GetMainQuestAcceptLogId(stage);
        mq.Accepted = true;
        mq.ClueDungeonUnlocked = true;

        if (cityData != null)
        {
            state.Flags.CharSheetPointsOffered = false;
            updatedCityData = QuestMapRules.RevealDungeonEntry(cityData, province, 1, true, null).UpdatedCityData;
        }

        return new(
            MainQuestContactOutcome.Part1Accepted,
            (ushort)(baseText + 1),
            acceptLog,
            new(province, 1, false),
            null,
            false,
            stage);
    }

    /// <summary>Recovers a Staff of Chaos piece, advances Main Quest stage, and awards Staff piece XP.</summary>
    public ushort? CompleteStaffPiece() => CompleteStaffPiece(false);

    /// <summary>Recovers a Staff of Chaos piece, optionally enforcing the ready/clue-recovered guard.</summary>
    public ushort? CompleteStaffPiece(bool requireReadyFlag)
    {
        ref var mq = ref quests.MainQuest;

        if (requireReadyFlag && !mq.Ready && !mq.ClueRecovered)
            return null;

        var oldPieces = mq.Stage;

        if (oldPieces >= QuestRules.TotalStaffPieces)
            return null;

        mq = default;
        mq.Stage = (byte)(oldPieces + 1);
        quests.ApplyStaffPieceCompleted(oldPieces);

        var xpGain = MainQuestCatalog.ComputeStaffPieceXp((byte)player.Identity.Level);
        player.Status.Xp += xpGain;
        return MainQuestCatalog.GetStaffPiecePickupTextId(oldPieces);
    }

    /// <summary>Starts the Imperial Palace Emperor audience finale, clearing all 12 held keys.</summary>
    public EmperorAudienceResult BeginEmperorAudience()
    {
        var gate = quests.EvaluateEmperorPalaceGate();

        if (gate != EmperorPalaceGateOutcome.BeginAudience)
            return new(gate, null, null, null, 0, null, null, ArenaAreaKind.City);

        player.Pack.HeldKeys.Fill(QuestRules.KeySlotEmpty);
        return RunFinalAudienceScene();
    }

    /// <summary>Builds the final Emperor audience cutscene and Imperial Palace transition plan.</summary>
    public EmperorAudienceResult RunFinalAudienceScene()
    {
        var endgame = Tables.Assets.Endgame;
        var mif = string.IsNullOrEmpty(endgame.ImperialPalaceMifAsset) ? "IMPPAL.MIF" : endgame.ImperialPalaceMifAsset;
        return new(
            EmperorPalaceGateOutcome.BeginAudience,
            endgame.EmperorIntroMovieAsset,
            endgame.EmperorVisionAsset,
            MainQuestCatalog.EmperorAudienceVisionTextId,
            QuestRules.EmperorVisionTextColor,
            endgame.CutsceneMusicAsset,
            mif,
            ArenaAreaKind.StartDungeon);
    }

    /// <summary>Completes the Jewel of Fire endgame victory and returns the victory epilogue plan.</summary>
    public EndgameSequencePlan FinishEndgameInLoot()
    {
        quests.ApplyGameCompleted();
        return QuestRules.BuildEndgameSequencePlan(Tables);
    }

    private MainQuestContactResult HandleMainQuestPersonMetCore(
        int buildingKind,
        CityDataTable? cityData,
        out CityDataTable? updatedCityData,
        int? offerChoice)
    {
        updatedCityData = cityData;
        var tables = Tables;
        ref var mq = ref quests.MainQuest;

        if (mq.Stage >= QuestRules.TotalStaffPieces)
            return new(MainQuestContactOutcome.NotRelevant, null, null, default, null, false, mq.Stage);

        var stage = (int)mq.Stage;
        var province = (int)tables.Main.MainQuestProvinces[stage];
        var baseText = MainQuestCatalog.MainQuestStageTextBase(stage);

        if (mq.ClueRecovered)
            return HandleClueTurnIn(buildingKind, stage, province, baseText, tables, cityData, out updatedCityData);

        var promptText = baseText;
        var isReoffer = false;

        if (mq.Spoken)
        {
            if (mq.Accepted)
            {
                return !mq.Ready
                    ? BuildAlreadyHandled(buildingKind, stage, tables)
                    : new(MainQuestContactOutcome.Part1Reminder, (ushort)(baseText + 5), null, default, null, false, stage);
            }

            promptText = (ushort)(baseText + 3);
            isReoffer = true;
        }

        if (!offerChoice.HasValue)
        {
            var outcome = isReoffer ? MainQuestContactOutcome.Part1ReofferPrompt : MainQuestContactOutcome.OfferPart1Prompt;
            return new(outcome, promptText, null, default, null, true, stage);
        }

        return ResolveMainQuestOfferDecision(offerChoice.Value == 0, cityData, out updatedCityData);
    }

    private MainQuestContactResult HandleClueTurnIn(
        int buildingKind,
        int stage,
        int province,
        ushort baseText,
        QuestCatalog tables,
        CityDataTable? cityData,
        out CityDataTable? updatedCityData)
    {
        updatedCityData = cityData;
        ref var mq = ref quests.MainQuest;

        if (mq.Spoken)
            return BuildAlreadyHandled(buildingKind, stage, tables);

        if (cityData != null)
        {
            state.Flags.CharSheetPointsOffered = false;
            updatedCityData = QuestMapRules.RevealDungeonEntry(cityData, province, 0, true, null).UpdatedCityData;
        }

        mq.Spoken = true;
        mq.ClueItemCarried = false;
        return new(
            MainQuestContactOutcome.Part2StaffDungeonRevealed,
            (ushort)(baseText + 4),
            MainQuestCatalog.GetMainQuestFoundLogId(stage),
            new(province, 0, true),
            null,
            false,
            stage);
    }

    private static MainQuestContactResult BuildAlreadyHandled(int buildingKind, int stage, QuestCatalog tables)
    {
        if (buildingKind is WorldGeography.BuildingKindMagesGuild or WorldGeography.BuildingKindTemple)
            return new(MainQuestContactOutcome.Passthrough, null, null, default, null, false, stage);

        return new(
            MainQuestContactOutcome.AlreadyMetNotice,
            null,
            null,
            default,
            tables.Assets.MainQuestAlreadyMetMessage,
            false,
            stage);
    }

    private static bool MatchesContactBuilding(QuestCatalog tables, int stage, int buildingKind, string? activeBuildingName)
    {
        var targetBldg = tables.Main.MainQuestBuildings[stage];

        if (targetBldg == 0)
            return buildingKind == WorldGeography.BuildingKindPalace;

        if (targetBldg == WorldGeography.BuildingKindMagesGuild)
            return buildingKind == WorldGeography.BuildingKindMagesGuild;

        if (targetBldg != WorldGeography.BuildingKindTemple || buildingKind != WorldGeography.BuildingKindTemple)
            return false;

        var requiredTemple = tables.Main.MainQuestTemples[stage];
        return string.IsNullOrEmpty(requiredTemple)
            || string.IsNullOrEmpty(activeBuildingName)
            || string.Equals(activeBuildingName, requiredTemple, StringComparison.OrdinalIgnoreCase);
    }
}
