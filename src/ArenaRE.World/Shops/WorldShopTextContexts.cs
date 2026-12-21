namespace ArenaRE;

/// <summary>Builds text-expansion contexts and expands template/logbook entries for building service flows.</summary>
[World]
public class WorldShopTextContexts(AppArenaContent content, WorldSession session)
{
    /// <summary>Gets the unpacked classic shop UI string and menu catalog.</summary>
    public ShopUiCatalog ShopUi => content.Catalog.Tables.Domains.UiScreens.ShopUi;

    /// <summary>Builds a general shop/merchant dialogue expansion context.</summary>
    public TextExpansionContext BuildShopContext(
        ArenaShopKind shopKind,
        string buildingTitle,
        string merchantName,
        string? itemName)
    {
        var ctx = new TextExpansionContext();
        ctx.ResetForDialogue(session.Player.Identity.IsFemale);
        ctx.Haggle.MerchantName = merchantName;
        ctx.Npc.NpcName = merchantName;
        ctx.Haggle.ItemName = itemName;
        ctx.Place.StoreName = shopKind == ArenaShopKind.EquipmentStore ? buildingTitle : null;
        ctx.Place.TavernName = shopKind == ArenaShopKind.Tavern ? buildingTitle : null;
        ctx.Place.TempleName = shopKind == ArenaShopKind.Temple ? buildingTitle : null;
        ctx.Place.PlayerTile = ResolveCurrentBuildingTile();
        ctx.World.ClockTotalMinutes = session.Clock.TotalMinutes;
        return ctx;
    }

    /// <summary>Builds a main-quest contact text expansion context for the given Staff of Chaos stage.</summary>
    public TextExpansionContext BuildMainQuestContext(
        ArenaShopKind shopKind,
        string buildingTitle,
        string merchantName,
        int stage)
    {
        var ctx = BuildShopContext(shopKind, buildingTitle, merchantName, null);
        ctx.Artifact.MainQuestStage = Math.Clamp(stage, 0, WorldQuests.TotalStaffPieces - 1);
        return ctx;
    }

    /// <summary>Builds an artifact rumor or informant text expansion context from the active artifact quest.</summary>
    public TextExpansionContext BuildArtifactContext(
        ArenaShopKind shopKind,
        string buildingTitle,
        string merchantName)
    {
        ref readonly var art = ref session.Quests.ArtifactQuest;
        var ctx = BuildShopContext(shopKind, buildingTitle, merchantName, null);
        ctx.Artifact.QuestArtifactIndex = art.Step;
        ctx.Artifact.Informant.Seed = art.TavernSeed == 0u ? 1u : art.TavernSeed;
        ctx.Artifact.MapDungeonProvinceIndex = art.Primary.Province;
        ctx.Artifact.ArtifactProvinceIndex = art.Second.Province;
        ctx.Artifact.Informant.StartMinutes = art.Timing.StartTime;
        ctx.Artifact.Informant.WaitDays = art.Timing.WaitDays;
        ctx.Artifact.Informant.Price = art.TargetOrPrice;
        return ctx;
    }

    /// <summary>Builds a tavern errand text expansion context.</summary>
    public TextExpansionContext BuildErrandContext(
        ArenaShopKind shopKind,
        string buildingTitle,
        string merchantName,
        in TavernErrandRecord rec)
    {
        var ctx = BuildShopContext(shopKind, buildingTitle, merchantName, null);
        ctx.Quest.Actors.RecordMode = 0;
        ctx.Quest.Header.RecordWord0 = rec.Header.Word0;
        ctx.Quest.Header.Flags = rec.Header.Flags;
        ctx.Quest.Header.SubValue = rec.Header.SubValue;
        ctx.Quest.Header.StartMinutes = rec.Header.StartMinutes;
        ctx.Quest.Header.DeadlineMinutes = rec.Header.DeadlineMinutes;
        ctx.Quest.Payload.GoalTile = new(rec.Endpoints.GoalX, rec.Endpoints.GoalY);
        ctx.Quest.Payload.GoalWords = rec.Endpoints.GoalWords;
        ctx.Quest.Header.RewardGold = rec.Endpoints.RewardGold;
        ctx.Quest.Header.BonusGold = rec.Endpoints.BonusGold;
        ctx.Quest.Payload.Seed = rec.Header.QuestSeed == 0u ? 1u : rec.Header.QuestSeed;
        ctx.Quest.Payload.PlaceKind = rec.Endpoints.PlaceKind;
        ctx.Quest.Payload.TargetLocationId = rec.Endpoints.TargetLocationId;
        ctx.Quest.Payload.GiverLocationId = rec.Endpoints.GiverLocationId;
        ctx.Quest.Actors.Word26 = rec.Word26;
        ctx.Quest.Actors.RelationIndex = rec.RelationIndex;
        ctx.Quest.Actors.PersonSex = rec.PersonSex;
        return ctx;
    }

    /// <summary>Builds a provincial palace radiant quest text expansion context.</summary>
    public TextExpansionContext BuildPalaceQuestContext(
        ArenaShopKind shopKind,
        string buildingTitle,
        string merchantName,
        in PalaceQuestRecord rec)
    {
        var ctx = BuildShopContext(shopKind, buildingTitle, merchantName, null);
        ctx.Quest.Actors.RecordMode = 0;
        ctx.Quest.Header.RecordWord0 = rec.Header.Word0;
        ctx.Quest.Header.Flags = rec.Header.Flags;
        ctx.Quest.Header.SubValue = rec.Header.SubValue;
        ctx.Quest.Header.StartMinutes = rec.Header.StartMinutes;
        ctx.Quest.Header.DeadlineMinutes = rec.Header.DeadlineMinutes;
        ctx.Quest.Payload.PlaceWordsAlt = rec.Endpoints.PlaceWordsAlt;
        ctx.Quest.Payload.GoalTile = new(rec.Endpoints.GoalX, rec.Endpoints.GoalY);
        ctx.Quest.Payload.GoalWords = rec.Endpoints.GoalWords;
        ctx.Quest.Header.RewardGold = rec.Endpoints.RewardGold;
        ctx.Quest.Header.BonusGold = rec.Endpoints.BonusGold;
        ctx.Quest.Payload.Seed = rec.Header.QuestSeed == 0u ? 1u : rec.Header.QuestSeed;
        ctx.Quest.Payload.PlaceKind = rec.Endpoints.PlaceKind;
        ctx.Quest.Payload.TargetLocationId = rec.Endpoints.TargetLocationId;
        ctx.Quest.Payload.GiverLocationId = rec.Endpoints.GiverLocationId;
        ctx.Quest.Actors.Word26 = rec.Word26;
        ctx.Quest.Actors.RelationIndex = rec.RelationIndex;
        ctx.Quest.Actors.PersonSex = rec.PersonSex;
        ctx.Quest.Actors.TargetKind = rec.Detail.TargetKind;
        ctx.Quest.Actors.TargetClass = rec.Detail.TargetClass;
        ctx.Quest.Actors.MonsterType = rec.Detail.MonsterType;
        ctx.Quest.Actors.AreaSubType = rec.Detail.AreaSubType;
        return ctx;
    }

    /// <summary>Expands a template entry using the live session RNG and falls back to <paramref name="fallback"/> if empty.</summary>
    public string ExpandTemplateOrFallback(int textId, TextExpansionContext ctx, string fallback)
    {
        if (content.IsLoaded && session.TextEngine.IsLoaded)
        {
            var expanded = session.TextEngine.GetRandomExpandedText(textId, session.Rng, ctx);

            if (!string.IsNullOrWhiteSpace(expanded))
                return TextFormattingRules.CollapseTextSpaces(TextFormattingRules.ReplaceNewlinesWithSpaces(expanded));
        }

        return fallback;
    }

    /// <summary>Expands a template entry using the live session RNG and wraps it to 60 columns for classic dialogue boxes.</summary>
    public string ExpandWrappedTemplateOrFallback(int textId, TextExpansionContext ctx, string fallback) =>
        TextFormattingRules.WrapDosText(ExpandTemplateOrFallback(textId, ctx, fallback), TextFormattingRules.DefaultWrapWidth);

    /// <summary>Expands and appends a dated entry to the player's quest logbook.</summary>
    public void AppendExpandedLogbookEntry(int logTextId, TextExpansionContext ctx)
    {
        var dateHeader = session.TextEngine.FormatOrdinalDate(session.Clock.TotalMinutes, includeYear: true);
        var body = ExpandTemplateOrFallback(logTextId, ctx, $"Quest note recorded in {session.Geography.Location.LocationName}.");
        QuestRules.AppendQuestLogEntry(session.State.Archive.Logbook, dateHeader, body);
    }

    private Vec2i ResolveCurrentBuildingTile()
    {
        var geo = session.Geography;
        var bldgIdx = geo.Place.ActiveBuildingIndex;

        if ((uint)bldgIdx < (uint)geo.CityBuildings.Count)
            return geo.CityBuildings[bldgIdx].Tile;

        return new(geo.Outdoor.Position.X >> 7, geo.Outdoor.Position.Y >> 7);
    }
}
