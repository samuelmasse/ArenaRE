namespace ArenaRE;

/// <summary>Resolves NPC greetings, rumors, pickpocketing, macro context, and dialogue category labels.</summary>
[Level]
public class LevelNpcDialogueService(
    AppArenaContent content,
    WorldSession session,
    LevelVoxelGrid grid,
    LevelPlayerMotor motor,
    LevelAiSystem ai)
{
    private const int TextNoGeneralRumor = 0x009F;
    private const int TextNoWorkRumor = 0x00A0;
    private const int TextGeneralRumor = 0x00B9;
    private const int TextQuestOfferBase = 0x00CC;
    private const int TextStealGoldBase = 0x0563;
    private const int TextStealEmpty = 0x0568;
    private const int GeneralRumorMaxChance = 20;
    private const ushort StealMaxGoldThreshold = 0x4E20;
    private const ushort GameFlagTalkDisabled = 0x4000;
    private const ushort MapFlagCityStreets = 0x0004;
    private const ushort LevelFlagWilderness = 0x0200;
    private const ushort WallCellGreetedBit = 0x0100;

    private NpcTalkCatalog TalkCat => content.Catalog.Tables.Domains.UiScreens.NpcTalk;

    /// <summary>Gets the player's current map tile coordinate.</summary>
    public Vec2i CurrentPlayerTile => new(motor.TileX, motor.TileY);

    /// <summary>Ensures <c>TEMPLATE.DAT</c> is loaded into the world text engine.</summary>
    public void EnsureTextEngineLoaded()
    {
        if (content.IsLoaded && !session.TextEngine.IsLoaded)
            session.TextEngine.Load();
    }

    /// <summary>Returns whether the player is currently in the overland wilderness.</summary>
    public bool IsInWilderness() =>
        grid.Meta.AreaKind == ArenaAreaKind.Wilderness
        || session.Geography.Location.AreaKind == ArenaAreaKind.Wilderness
        || (session.State.Save.Meta.SavedLevelFlags & LevelFlagWilderness) != 0;

    /// <summary>Returns true and outputs the wilderness refusal string when currently in the wilderness.</summary>
    public bool CheckWildernessNoIdea(out string message)
    {
        if (!IsInWilderness())
        {
            message = string.Empty;
            return false;
        }

        message = TalkCat.Messages.WildNoIdea;
        return true;
    }

    /// <summary>Returns whether the conditional 10th Main Quest dungeon entry should appear in <c>Where is...</c>.</summary>
    public bool IsMainQuestPlaceListed(in NpcTalkFlags flags) =>
        session.Quests.MainQuest.Active
        && !session.Quests.MainQuest.ClueDungeonUnlocked
        && !flags.MainQuestTold
        && session.Quests.GetNextMainQuestStage() < WorldQuests.TotalStaffPieces;

    /// <summary>Returns the unpacked 9- or 10-entry <c>Where is...</c> category labels for the current area.</summary>
    public string[] GetWhereIsCategoryLabels(in NpcTalkFlags flags)
    {
        var isWild = IsInWilderness();
        var includeMainQuest = IsMainQuestPlaceListed(in flags);
        var count = includeMainQuest ? LevelNpcTalkRules.WhereIsBaseItemCount + 1 : LevelNpcTalkRules.WhereIsBaseItemCount;
        var labels = new string[count];
        var menus = TalkCat.Menus;
        var source = isWild ? menus.WhereIsWildLabels : menus.WhereIsCityLabels;

        for (var i = 0; i < LevelNpcTalkRules.WhereIsBaseItemCount; i++)
            labels[i] = LevelNpcTalkRules.GetStringAt(source, i);

        if (includeMainQuest)
        {
            var stage = Math.Clamp(session.Quests.GetNextMainQuestStage(), 0, WorldQuests.TotalStaffPieces - 1);
            var mqEntry = LevelNpcTalkRules.GetStringAt(menus.MainQuestPlaceNames, stage);
            labels[LevelNpcTalkRules.WhereIsBaseItemCount] = mqEntry.Length > 0
                ? mqEntry
                : MainQuestCatalog.StaffStages[stage].StaffDungeonName;
        }

        return labels;
    }

    /// <summary>Populates a <see cref="TextExpansionContext"/> for the addressed NPC and current world state.</summary>
    public TextExpansionContext BuildTextContext(in NpcTalkIdentity identity)
    {
        var stage = Math.Clamp(session.Quests.GetNextMainQuestStage(), 0, WorldQuests.TotalStaffPieces - 1);
        var staffStage = stage < MainQuestCatalog.StaffStages.Count ? MainQuestCatalog.StaffStages[stage] : default;
        var ctx = new TextExpansionContext();
        ctx.Npc.NpcSeed = identity.NpcSeed;
        ctx.Npc.ClickedActorSlotOffset = identity.ClickedActorSlotOffset;
        ctx.Npc.NpcIsFemale = identity.NpcIsFemale;
        ctx.Npc.NpcRaceIndex = identity.NpcRaceIndex;
        ctx.Npc.NpcClassIndex = identity.NpcClassIndex;
        ctx.Npc.NpcOccupationRollSeed = (ushort)(session.Clock.PitTicks & 0xFFFFu);
        ctx.Npc.SubjectGender = identity.NpcIsFemale ? SubjectGender.Female : SubjectGender.Male;
        ctx.Place.PlayerTile = new(motor.TileX, motor.TileY);
        ctx.World.WildPos = new((ushort)motor.Position.X, (ushort)motor.Position.Y);
        ctx.World.DungeonPos = new((ushort)session.Geography.Outdoor.Position.X, (ushort)session.Geography.Outdoor.Position.Y);
        ctx.World.UseDungeonWildSeed = (session.State.Flags.GameFlags & GameFlagTalkDisabled) != 0;
        ctx.World.ClockTotalMinutes = session.Clock.TotalMinutes;
        ctx.World.CityRulerSeed = session.Geography.Location.LocationSeed;
        ctx.Quest.Extra.MainQuestTown = staffStage.TownName;
        ctx.Quest.Extra.MainQuestContact = staffStage.ContactBuilding;
        ctx.Quest.Text.QuestDungeonName = staffStage.StaffDungeonName;
        ctx.Quest.Extra.ClueName = staffStage.ClueItemName;
        return ctx;
    }

    /// <summary>Resolves the addressed NPC's display name via <c>%n</c> macro expansion.</summary>
    public string ResolveNpcDisplayName(in NpcTalkIdentity identity)
    {
        EnsureTextEngineLoaded();

        if (content.IsLoaded)
        {
            var generated = session.TextEngine.ExpandMacros("%n", BuildTextContext(in identity), session.Rng);

            if (!string.IsNullOrWhiteSpace(generated))
                return generated;
        }

        return string.Empty;
    }

    /// <summary>Expands a <c>TEMPLATE.DAT</c> dialogue template with current weather/time/season suffix selection.</summary>
    public string ExpandTalkTemplate(int templateId, TextExpansionContext ctx)
    {
        if (!session.TextEngine.IsLoaded)
            return string.Empty;

        var suffix = session.TextEngine.SelectTemplateLetter();
        return session.TextEngine.GetExpandedText(templateId, ctx, session.Rng, suffix != '\0' ? suffix : null);
    }

    /// <summary>Selects and expands the NPC's first or repeat greeting, updating greeted state on the tile/flags.</summary>
    public string TalkGreeting(ref NpcTalkIdentity identity, ref NpcTalkFlags flags)
    {
        EnsureTextEngineLoaded();
        var isStreet = identity.FlatKind < 0;
        var wallGreeted = !isStreet
            && grid.InBounds(identity.NpcTile.X, identity.NpcTile.Y)
            && (grid.GetWall(identity.NpcTile.X, identity.NpcTile.Y) & WallCellGreetedBit) != 0;
        var effectiveGreeted = isStreet ? flags.HasGreeted : (flags.HasGreeted || wallGreeted);
        var textId = LevelNpcTalkRules.SelectGreetingTextId(
            isStreet,
            ref effectiveGreeted,
            identity.FlatKind,
            session.Player.Identity.IsFemale,
            TalkCat.Tables.FlatGreetings,
            out var subjectGender);
        flags.HasGreeted = effectiveGreeted;

        if (!isStreet)
        {
            identity.NpcIsFemale = subjectGender == SubjectGender.Female;

            if (grid.InBounds(identity.NpcTile.X, identity.NpcTile.Y))
            {
                var curWall = grid.GetWall(identity.NpcTile.X, identity.NpcTile.Y);
                grid.SetWall(identity.NpcTile.X, identity.NpcTile.Y, (ushort)(curWall | WallCellGreetedBit));
            }
        }

        var ctx = BuildTextContext(in identity);
        ctx.Npc.SubjectGender = subjectGender;
        return ExpandTalkTemplate(textId, ctx);
    }

    /// <summary>Resolves General or Work rumor text using the active rumor RNG state.</summary>
    public NpcRumorResolution ResolveRumor(in NpcTalkIdentity identity, in NpcTalkFlags flags, NpcRumorCategory category)
    {
        EnsureTextEngineLoaded();

        if (category is NpcRumorCategory.General or NpcRumorCategory.Local)
            return ResolveGeneralRumor(in identity, in flags, category);

        if (!flags.HasWorkRumor)
        {
            var noWork = ExpandTalkTemplate(TextNoWorkRumor, BuildTextContext(in identity));
            return new(NpcRumorCategory.Work, TextNoWorkRumor, noWork, false, true, default, LevelNpcTalkRules.InvalidSentinel);
        }

        if (CheckWildernessNoIdea(out var wildMsg))
            return new(NpcRumorCategory.Work, 0, wildMsg, false, false, default, LevelNpcTalkRules.InvalidSentinel);

        var noWorkText = ExpandTalkTemplate(TextNoWorkRumor, BuildTextContext(in identity));
        return new(NpcRumorCategory.Work, TextNoWorkRumor, noWorkText, false, true, default, LevelNpcTalkRules.InvalidSentinel);
    }

    /// <summary>Executes a pickpocket attempt against the live NPC Ent or synthetic NPC.</summary>
    public NpcPickpocketResolution TryPickpocket(in NpcTalkIdentity identity)
    {
        EnsureTextEngineLoaded();

        if (identity.NpcActor.IsAlive)
            return TryPickpocketLiveEnt(in identity);

        return TryPickpocketSynthetic(in identity);
    }

    /// <summary>Restores the saved RNG seed captured when dialogue opened.</summary>
    public void EndDialogue(uint savedRngSeed)
    {
        if (savedRngSeed != 0)
            session.Rng.Seed = savedRngSeed;
    }

    /// <summary>Reseeds the world RNG from the low 16-bit PIT tick word before opening the Rumor Type menu.</summary>
    public void SeedRumorsFromPitTicks() =>
        session.Rng.Seed = (ushort)(session.Clock.PitTicks & 0xFFFFu);

    private NpcRumorResolution ResolveGeneralRumor(in NpcTalkIdentity identity, in NpcTalkFlags flags, NpcRumorCategory category)
    {
        if (!flags.HasGeneralRumor)
        {
            var noRumor = ExpandTalkTemplate(TextNoGeneralRumor, BuildTextContext(in identity));
            return new(category, TextNoGeneralRumor, noRumor, false, true, default, LevelNpcTalkRules.InvalidSentinel);
        }

        var roll = session.Rng.Next() % 100u;
        var threshold = (uint)Math.Min((session.Player.Identity.Level + 1) * 2, GeneralRumorMaxChance);

        if (category == NpcRumorCategory.Local || roll > threshold)
        {
            var generalText = ExpandTalkTemplate(TextGeneralRumor, BuildTextContext(in identity));
            return new(category, TextGeneralRumor, generalText, false, true, default, LevelNpcTalkRules.InvalidSentinel);
        }

        if (!TryOfferArtifactQuest())
        {
            var noRumor = ExpandTalkTemplate(TextNoGeneralRumor, BuildTextContext(in identity));
            return new(category, TextNoGeneralRumor, noRumor, false, true, default, LevelNpcTalkRules.InvalidSentinel);
        }

        ref readonly var art = ref session.Quests.ArtifactQuest;
        var offerTextId = TextQuestOfferBase + art.Step;
        var targetTile = new Vec2i((int)(art.TavernSeed & 0xFFu), (int)((art.TavernSeed >> 8) & 0xFFu));
        var ctx = BuildTextContext(in identity);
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
        var offerText = ExpandTalkTemplate(offerTextId, ctx);
        ctx.Place.PlaceSourceMode = 0xFF;

        if (offerText.Length == 0 && content.IsLoaded)
        {
            var fallback = ExpandTalkTemplate(TextNoGeneralRumor, BuildTextContext(in identity));
            return new(category, TextNoGeneralRumor, fallback, false, true, default, LevelNpcTalkRules.InvalidSentinel);
        }

        return new(category, offerTextId, offerText, true, false, targetTile, LevelNpcTalkRules.InvalidSentinel);
    }

    private bool TryOfferArtifactQuest()
    {
        if (!content.IsLoaded)
            return false;

        var classes = content.Catalog.Characters.Classes;

        if (classes.Count == 0)
            return false;

        uint[] taverns = [.. session.Geography.BuildCityBuildingDirectory().Taverns];
        var classDef = classes[Math.Clamp(session.Player.Identity.ClassIndex, 0, classes.Count - 1)];
        var rolls = new WorldQuestRolls(content, session.Rng, session.Quests, session.State);
        var artifactFlow = new WorldArtifactQuestFlow(content, session.Rng, session.Player, session.Quests, rolls);
        return artifactFlow.TryOfferArtifactQuest(
            session.Geography.Location.ProvinceIndex,
            session.Clock.TotalMinutes,
            taverns,
            classDef);
    }

    private NpcPickpocketResolution TryPickpocketLiveEnt(in NpcTalkIdentity identity)
    {
        var succeeded = ai.TryPickpocketNpc(identity.NpcActor, out var aiMessage, out var stolenGold, out var guardsAlerted);
        var templateId = 0;
        var displayMessage = aiMessage;

        if (succeeded)
        {
            templateId = stolenGold <= 0 ? TextStealEmpty : TextStealGoldBase + Math.Clamp(stolenGold - 1, 0, 3);
            var bsaText = ExpandTalkTemplate(templateId, BuildTextContext(in identity));

            if (bsaText.Length > 0)
                displayMessage = bsaText;
        }
        else if (guardsAlerted)
            ai.AlertCityGuards();

        return new(succeeded, stolenGold, guardsAlerted, guardsAlerted, templateId, displayMessage);
    }

    private NpcPickpocketResolution TryPickpocketSynthetic(in NpcTalkIdentity identity)
    {
        var lockLevel = (byte)(4 - session.Geography.Location.LocationKind);
        var (succeeded, chance) = LevelNpcTalkRules.RollLockpickDefault(content, session.Rng, session.Player, lockLevel);

        if (succeeded)
        {
            if (session.Rng.Next() >= StealMaxGoldThreshold)
            {
                var emptyText = ExpandTalkTemplate(TextStealEmpty, BuildTextContext(in identity));
                return new(true, 0, false, false, TextStealEmpty, emptyText);
            }

            var goldRoll = session.Rng.Range(0, 4);
            var addedGold = goldRoll + 1;
            session.Player.Status.Gold += (uint)addedGold;
            var textId = TextStealGoldBase + goldRoll;
            var stolenText = ExpandTalkTemplate(textId, BuildTextContext(in identity));
            return new(true, addedGold, false, false, textId, stolenText);
        }

        if (LevelNpcTalkRules.RollTheftWitnessed(chance, session.Rng))
        {
            var alerted = TryAlertTownGuards();
            var caughtMsg = content.Catalog.Tables.Domains.LevelSim.CombatAndAi.StealFailMessage;
            motor.ShowMessage(caughtMsg, 60);
            return new(false, 0, true, alerted, 0, caughtMsg);
        }

        var failMsg = content.Catalog.Tables.Domains.LevelSim.CombatAndAi.StealFailMessage;
        motor.ShowMessage(failMsg, 45);
        return new(false, 0, false, false, 0, failMsg);
    }

    private bool TryAlertTownGuards()
    {
        if (ai.HasHostileEnemiesNearby())
            return false;

        var inCityStreets = grid.Meta.AreaKind == ArenaAreaKind.City
            || (session.State.Save.Meta.SavedMapFlags & MapFlagCityStreets) != 0;

        if (!inCityStreets)
        {
            var bldg = session.Geography.Place.BuildingKind;

            if (grid.Meta.AreaKind != ArenaAreaKind.Interior
                || bldg == WorldGeography.BuildingKindCrypt
                || bldg == WorldGeography.BuildingKindTower)
                return false;
        }

        ai.CalmEveryone();
        ai.ScheduleGuardArrival(false);
        ai.AlertCityGuards();
        return true;
    }
}
