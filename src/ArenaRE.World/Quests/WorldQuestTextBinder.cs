namespace ArenaRE;

/// <summary>Binds active Main, Artifact, Palace, and Tavern quest records into <see cref="TextExpansionContext"/>.</summary>
[World]
public class WorldQuestTextBinder(
    AppArenaContent content,
    ArenaRng rng,
    WorldQuests quests,
    WorldTextEngine textEngine)
{
    private QuestCatalog Tables => content.Catalog.Tables.Domains.WorldDomain.Quests;

    /// <summary>Populates <paramref name="ctx"/> with active Main, Artifact, Palace, or Tavern quest fields.</summary>
    public void PopulateQuestTextContext(
        TextExpansionContext ctx,
        uint? currentMinutes,
        PalaceQuestRecord? palaceQuest,
        TavernErrandRecord? tavernErrand,
        string? targetAreaName,
        bool bindArtifactQuest,
        bool bindMainQuest)
    {
        ClearExplicitOverrides(ctx);

        if (currentMinutes.HasValue)
            ctx.World.ClockTotalMinutes = currentMinutes.Value;

        if (bindMainQuest)
            ctx.Artifact.MainQuestStage = Math.Clamp((int)quests.MainQuest.Stage, 0, QuestRules.TotalStaffPieces - 1);

        if (bindArtifactQuest)
            BindArtifactFields(ctx);

        if (palaceQuest.HasValue)
            BindPalaceQuest(ctx, palaceQuest.Value, targetAreaName);
        else if (tavernErrand.HasValue)
            BindTavernErrand(ctx, tavernErrand.Value, targetAreaName);
        else if (!string.IsNullOrEmpty(targetAreaName))
            ctx.Quest.Text.TargetAreaName = targetAreaName;
    }

    /// <summary>Populates <paramref name="ctx"/> for Palace quest slot <paramref name="slotIndex"/> (0..3).</summary>
    public void PopulatePalaceQuestTextContext(TextExpansionContext ctx, int slotIndex) =>
        PopulatePalaceQuestTextContext(ctx, slotIndex, null, null);

    /// <summary>Populates <paramref name="ctx"/> for Palace quest slot <paramref name="slotIndex"/> with clock and area override.</summary>
    public void PopulatePalaceQuestTextContext(
        TextExpansionContext ctx,
        int slotIndex,
        uint? currentMinutes,
        string? targetAreaName)
    {
        if ((uint)slotIndex < QuestRules.QuestSlotCount)
        {
            PopulateQuestTextContext(
                ctx,
                currentMinutes,
                SelectPalaceQuestRecord(slotIndex),
                null,
                targetAreaName,
                true,
                true);
        }
    }

    /// <summary>Populates <paramref name="ctx"/> for Tavern errand slot <paramref name="slotIndex"/> (0..3).</summary>
    public void PopulateTavernErrandTextContext(TextExpansionContext ctx, int slotIndex) =>
        PopulateTavernErrandTextContext(ctx, slotIndex, null);

    /// <summary>Populates <paramref name="ctx"/> for Tavern errand slot <paramref name="slotIndex"/> with clock minutes.</summary>
    public void PopulateTavernErrandTextContext(TextExpansionContext ctx, int slotIndex, uint? currentMinutes)
    {
        if ((uint)slotIndex < QuestRules.QuestSlotCount)
            PopulateQuestTextContext(ctx, currentMinutes, null, quests.Slots.TavernErrands[slotIndex], null, true, true);
    }

    /// <summary>Populates <paramref name="ctx"/> for the active Artifact Quest chain.</summary>
    public void PopulateArtifactQuestTextContext(TextExpansionContext ctx) =>
        PopulateArtifactQuestTextContext(ctx, null);

    /// <summary>Populates <paramref name="ctx"/> for the active Artifact Quest chain with clock minutes.</summary>
    public void PopulateArtifactQuestTextContext(TextExpansionContext ctx, uint? currentMinutes) =>
        PopulateQuestTextContext(ctx, currentMinutes, null, null, null, true, false);

    /// <summary>Populates <paramref name="ctx"/> for the active Staff of Chaos Main Quest stage.</summary>
    public void PopulateMainQuestTextContext(TextExpansionContext ctx) =>
        PopulateQuestTextContext(ctx, null, null, null, null, false, true);

    /// <summary>Expands a quest text template through <see cref="WorldTextEngine"/> using <paramref name="ctx"/>.</summary>
    public string ExpandQuestText(TextExpansionContext ctx, string template) =>
        textEngine.ExpandMacros(template, ctx, rng);

    /// <summary>Expands a Palace Person-goal dungeon name template and caches it in TargetAreaName.</summary>
    public string ExpandPersonDungeonName(int slotIndex, TextExpansionContext ctx)
    {
        if ((uint)slotIndex >= QuestRules.QuestSlotCount)
            return string.Empty;

        var templates = Tables.Main.PersonDungeonTemplates;
        var variant = Math.Clamp((int)quests.Slots.PalaceQuests[slotIndex].Detail.PersonVariant, 0, templates.Length - 1);
        var template = templates[variant];
        PopulatePalaceQuestTextContext(ctx, slotIndex);
        var expanded = textEngine.ExpandMacros(template, ctx, rng);
        quests.Runtime.TargetAreaName = expanded;
        ctx.Quest.Text.TargetAreaName = expanded;
        return expanded;
    }

    private static void ClearExplicitOverrides(TextExpansionContext ctx)
    {
        var text = ctx.Quest.Text;
        text.QuestGiverName = null;
        text.QuestRecipientName = null;
        text.QuestItemName = null;
        text.QuestMonsterName = null;
        text.QuestDungeonName = null;
        text.QuestTownName = null;
        text.QuestProvinceName = null;

        var extra = ctx.Quest.Extra;
        extra.QuestArtifactName = null;
        extra.MainQuestTown = null;
        extra.MainQuestContact = null;
        extra.NearestEnemy = null;
        extra.PlayerTitle = null;

        ctx.Quest.Header.DaysLeft = null;
        ctx.Place.ObjectName = null;
    }

    private void BindArtifactFields(TextExpansionContext ctx)
    {
        ref readonly var art = ref quests.ArtifactQuest;
        ctx.Artifact.QuestArtifactIndex = Math.Clamp((int)art.Step, 0, MainQuestCatalog.ArtifactStepCount - 1);
        ctx.Artifact.Informant.Seed = art.TavernSeed != 0 ? art.TavernSeed : 1u;
        ctx.World.DefaultPlaceWords = art.TavernWords;
        ctx.Artifact.MapDungeonProvinceIndex = art.Primary.Province < CityDataTable.ProvinceCount ? art.Primary.Province : 0;
        ctx.Artifact.ArtifactProvinceIndex = art.Second.Province < CityDataTable.ProvinceCount ? art.Second.Province : 0;
        ctx.Artifact.Informant.StartMinutes = art.Timing.StartTime;
        ctx.Artifact.Informant.WaitDays = art.Timing.WaitDays;
        ctx.Artifact.Informant.Price = art.TargetOrPrice;
        ctx.Place.PlaceSourceMode = quests.Runtime.InformantActiveFlag;
    }

    private void BindPalaceQuest(TextExpansionContext ctx, in PalaceQuestRecord q, string? targetAreaName)
    {
        BindCommonRecord(ctx, in q.Header, in q.Endpoints, q.Word26, q.RelationIndex, q.PersonSex);
        var actors = ctx.Quest.Actors;
        actors.TargetKind = q.Detail.TargetKind;
        actors.TargetClass = q.Detail.TargetClass;
        actors.MonsterType = q.Detail.MonsterType;
        actors.AreaSubType = q.Detail.AreaSubType;
        actors.RecordMode = quests.Runtime.HasCompletedPalaceQuest ? (byte)1 : (byte)0;
        ctx.Quest.Text.TargetAreaName = !string.IsNullOrEmpty(targetAreaName) ? targetAreaName : quests.Runtime.TargetAreaName;
    }

    private PalaceQuestRecord SelectPalaceQuestRecord(int slotIndex)
    {
        if (quests.Runtime.HasCompletedPalaceQuest)
        {
            var completedKind = (quests.Slots.LastCompletedPalaceQuest.Header.Flags & 0x00C0) >> 6;

            if ((completedKind & 1) != 0)
                return quests.Slots.LastCompletedPalaceQuest;
        }

        return quests.Slots.PalaceQuests[slotIndex];
    }

    private void BindTavernErrand(TextExpansionContext ctx, in TavernErrandRecord e, string? targetAreaName)
    {
        BindCommonRecord(ctx, in e.Header, in e.Endpoints, e.Word26, e.RelationIndex, e.PersonSex);
        ctx.Quest.Actors.RecordMode = 0;
        ctx.Quest.Text.TargetAreaName = !string.IsNullOrEmpty(targetAreaName) ? targetAreaName : quests.Runtime.TargetAreaName;
    }

    private static void BindCommonRecord(
        TextExpansionContext ctx,
        in QuestRecordHeader h,
        in QuestRecordEndpoints ep,
        ushort word26,
        byte relationIndex,
        byte personSex)
    {
        var header = ctx.Quest.Header;
        header.RecordWord0 = h.Word0;
        header.Flags = h.Flags;
        header.SubValue = h.SubValue;
        header.StartMinutes = h.StartMinutes;
        header.DeadlineMinutes = h.DeadlineMinutes;
        header.RewardGold = ep.RewardGold;
        header.BonusGold = ep.BonusGold;

        var payload = ctx.Quest.Payload;
        payload.Seed = h.QuestSeed != 0 ? h.QuestSeed : 1u;
        payload.PlaceWordsAlt = ep.PlaceWordsAlt;
        payload.GoalTile = new(ep.GoalX, ep.GoalY);
        payload.GoalWords = ep.GoalWords;
        payload.PlaceKind = ep.PlaceKind;
        payload.TargetLocationId = ep.TargetLocationId;
        payload.GiverLocationId = ep.GiverLocationId;

        var actors = ctx.Quest.Actors;
        actors.Word26 = word26;
        actors.RelationIndex = relationIndex;
        actors.PersonSex = personSex;
    }
}
