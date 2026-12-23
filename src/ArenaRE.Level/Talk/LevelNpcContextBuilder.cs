namespace ArenaRE;

/// <summary>Pure NPC dialogue context builders, category label lookups, and crime-zone checks.</summary>
public static class LevelNpcContextBuilder
{
    private const ushort GameFlagTalkDisabled = 0x4000;
    private const ushort MapFlagCityStreets = 0x0004;

    /// <summary>Builds the 9- or 10-entry <c>Where is...</c> category label list for the current area.</summary>
    public static string[] BuildWhereIsCategoryLabels(
        NpcTalkMenus menus, bool isWild, bool includeMainQuest, int nextMainQuestStage)
    {
        var count = includeMainQuest ? LevelNpcTalkRules.WhereIsBaseItemCount + 1 : LevelNpcTalkRules.WhereIsBaseItemCount;
        var labels = new string[count];
        var source = isWild ? menus.WhereIsWildLabels : menus.WhereIsCityLabels;

        for (var i = 0; i < LevelNpcTalkRules.WhereIsBaseItemCount; i++)
            labels[i] = LevelNpcTalkRules.GetStringAt(source, i);

        if (includeMainQuest)
        {
            var stage = Math.Clamp(nextMainQuestStage, 0, WorldQuests.TotalStaffPieces - 1);
            var mqEntry = LevelNpcTalkRules.GetStringAt(menus.MainQuestPlaceNames, stage);
            labels[LevelNpcTalkRules.WhereIsBaseItemCount] = mqEntry.Length > 0
                ? mqEntry
                : MainQuestCatalog.StaffStages[stage].StaffDungeonName;
        }

        return labels;
    }

    /// <summary>Populates a <see cref="TextExpansionContext"/> for the addressed NPC and current world state.</summary>
    public static TextExpansionContext BuildTextContext(
        in NpcTalkIdentity identity,
        int nextMainQuestStage,
        Vec2i playerTile,
        Vec3i playerPos,
        Vec3i outdoorPos,
        uint pitTicks,
        uint totalMinutes,
        uint locationSeed,
        ushort gameFlags)
    {
        var stage = Math.Clamp(nextMainQuestStage, 0, WorldQuests.TotalStaffPieces - 1);
        var staffStage = stage < MainQuestCatalog.StaffStages.Count ? MainQuestCatalog.StaffStages[stage] : default;
        var ctx = new TextExpansionContext();
        ctx.Npc.NpcSeed = identity.NpcSeed;
        ctx.Npc.ClickedActorSlotOffset = identity.ClickedActorSlotOffset;
        ctx.Npc.NpcIsFemale = identity.NpcIsFemale;
        ctx.Npc.NpcRaceIndex = identity.NpcRaceIndex;
        ctx.Npc.NpcClassIndex = identity.NpcClassIndex;
        ctx.Npc.NpcOccupationRollSeed = (ushort)(pitTicks & 0xFFFFu);
        ctx.Npc.SubjectGender = identity.NpcIsFemale ? SubjectGender.Female : SubjectGender.Male;
        ctx.Place.PlayerTile = playerTile;
        ctx.World.WildPos = new((ushort)playerPos.X, (ushort)playerPos.Y);
        ctx.World.DungeonPos = new((ushort)outdoorPos.X, (ushort)outdoorPos.Y);
        ctx.World.UseDungeonWildSeed = (gameFlags & GameFlagTalkDisabled) != 0;
        ctx.World.ClockTotalMinutes = totalMinutes;
        ctx.World.CityRulerSeed = locationSeed;
        ctx.Quest.Extra.MainQuestTown = staffStage.TownName;
        ctx.Quest.Extra.MainQuestContact = staffStage.ContactBuilding;
        ctx.Quest.Text.QuestDungeonName = staffStage.StaffDungeonName;
        ctx.Quest.Extra.ClueName = staffStage.ClueItemName;
        return ctx;
    }

    /// <summary>Populates artifact quest offer fields on <paramref name="ctx"/> and returns the informant tavern tile.</summary>
    public static Vec2i PopulateArtifactOfferContext(TextExpansionContext ctx, in ArtifactQuestState art)
    {
        var targetTile = new Vec2i((int)(art.TavernSeed & 0xFFu), (int)((art.TavernSeed >> 8) & 0xFFu));
        ctx.Place.TargetPlace = targetTile;
        ctx.Place.PlaceSourceMode = 0;
        ctx.World.DefaultPlaceWords = art.TavernWords;
        ctx.Artifact.QuestArtifactIndex = art.Step;
        ctx.Artifact.Informant.Seed = art.TavernSeed != 0u ? art.TavernSeed : 1u;
        ctx.Artifact.Informant.Price = art.TargetOrPrice;
        ctx.Artifact.Informant.StartMinutes = art.Timing.StartTime;
        ctx.Artifact.Informant.WaitDays = art.Timing.WaitDays;
        ctx.Artifact.MapDungeonProvinceIndex = art.Primary.Province;
        ctx.Artifact.ArtifactProvinceIndex = art.Second.Province;
        return targetTile;
    }

    /// <summary>Returns whether witnessed theft in the current area can summon town guards.</summary>
    public static bool IsGuardedTownArea(ArenaAreaKind areaKind, ushort savedMapFlags, int buildingKind)
    {
        if (areaKind == ArenaAreaKind.City || (savedMapFlags & MapFlagCityStreets) != 0)
            return true;

        return areaKind == ArenaAreaKind.Interior
            && buildingKind != WorldGeography.BuildingKindCrypt
            && buildingKind != WorldGeography.BuildingKindTower;
    }
}
