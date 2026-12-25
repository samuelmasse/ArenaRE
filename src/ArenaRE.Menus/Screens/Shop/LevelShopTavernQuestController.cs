namespace ArenaRE;

/// <summary>Handles Tavern rumors, artifact informants, and tavern errand generation/acceptance.</summary>
[Level]
public class LevelShopTavernQuestController(
    AppArenaContent content,
    WorldSession session,
    WorldCityQuestDirectory cityQuestDirectory,
    WorldShopQuestBundle quests,
    WorldShopTextContexts textContexts,
    LevelPlayerMotor motor,
    LevelShopRuntime runtime,
    LevelShopContextLoader contextLoader,
    LevelShopHaggleController haggleController)
{
    /// <summary>Seeds the rumor RNG from PIT ticks and opens the stacked General/Work Rumor Type submenu.</summary>
    public void OpenRumorTypeMenu()
    {
        session.Rng.Seed = (ushort)(session.Clock.PitTicks & 0xFFFFu);
        runtime.Data.Nav.ActiveMenuPage = ShopMenuPage.TavernRumorType;
        runtime.Data.Nav.StatusMessage = string.Empty;
    }

    /// <summary>Resolves a General or Work rumor selection from the Tavern Rumor Type submenu.</summary>
    public void RunTavernRumorChoice(bool isWork)
    {
        runtime.Data.Nav.ActiveMenuPage = ShopMenuPage.Root;
        var clockLo = (ushort)(session.Clock.TotalMinutes & 0xFFFFu);
        var playerX = (ushort)(motor.CameraPosition.X & 0xFFFF);
        var hashByte = (byte)((ushort)(clockLo + playerX) >> 3);

        if (!isWork)
        {
            ShowGeneralTavernRumor(hashByte);
            return;
        }

        ShowWorkTavernRumor();
    }

    private void ShowGeneralTavernRumor(byte hashByte)
    {
        ref readonly var id = ref runtime.Data.BuildingIdentity;
        ref readonly var profile = ref runtime.Data.BuildingProfile;
        var ctx = textContexts.BuildShopContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName, null);

        if ((BitOperations.PopCount(hashByte) & 1) != 0)
        {
            ShowTavernRumorBox(0x009F, ctx, QuestRules.DefaultQuestTextColor);
            return;
        }

        ref var completed = ref session.Quests.Slots.LastCompletedPalaceQuest;

        if (completed.Header.Kind != QuestKind.Free)
        {
            var completedCtx = textContexts.BuildPalaceQuestContext(
                id.ShopKind, profile.BuildingTitle, profile.MerchantName, in completed);
            var textId = 0x00A1 + Math.Clamp((int)completed.Header.Stage, 0, 7);
            completed = default;
            ShowTavernRumorBox(textId, completedCtx, QuestRules.DefaultQuestTextColor);
            return;
        }

        ShowTavernRumorBox(0x00B9, ctx, QuestRules.DefaultQuestTextColor);
    }

    private void ShowWorkTavernRumor()
    {
        ref readonly var id = ref runtime.Data.BuildingIdentity;
        ref readonly var profile = ref runtime.Data.BuildingProfile;
        var palaceQuests = session.Quests.Slots.PalaceQuests;

        for (var i = 0; i < palaceQuests.Length; i++)
        {
            if (palaceQuests[i].Header.Kind == QuestKind.Offered)
            {
                var ctx = textContexts.BuildPalaceQuestContext(
                    id.ShopKind,
                    profile.BuildingTitle,
                    profile.MerchantName,
                    in palaceQuests[i]);
                var textId = 0x00C5 + Math.Clamp((int)palaceQuests[i].Header.Stage, 0, 7);
                ShowTavernRumorBox(textId, ctx, QuestRules.DefaultQuestTextColor);
                return;
            }
        }

        var generalCtx = textContexts.BuildShopContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName, null);
        ShowTavernRumorBox(0x00C4, generalCtx, QuestRules.DefaultQuestTextColor);
    }

    private void ShowTavernRumorBox(int textId, TextExpansionContext ctx, byte textColor)
    {
        if (content.IsLoaded && !session.TextEngine.IsLoaded)
            session.TextEngine.Load();

        var suffix = session.TextEngine.SelectTemplateLetter();
        var expanded = session.TextEngine.IsLoaded
            ? session.TextEngine.GetExpandedText(textId, ctx, session.Rng, suffix != '\0' ? suffix : null)
            : string.Empty;
        var wrapped = TextFormattingRules.WrapDosText(expanded, 60);
        contextLoader.Transitions.DissolveMessageBoxIn(wrapped, textColor, false);
    }

    /// <summary>Handles active quest turn-ins or generates a new tavern errand offer.</summary>
    public void RunErrands()
    {
        if (contextLoader.TryHandleQuestTurnIn(out var turnInMessage))
        {
            runtime.Data.Nav.StatusMessage = turnInMessage;
            return;
        }

        var geo = session.Geography;
        var dir = cityQuestDirectory.ResolveCityBuildingDirectory();

        if (!quests.SideQuests.Errands.TryGenerateTavernErrand(
            (byte)geo.Location.LocationId,
            session.Clock.TotalMinutes,
            (byte)session.Player.Identity.Level,
            dir,
            out var slotIdx))
        {
            runtime.Data.Nav.StatusMessage = "No one here has any errands to offer right now.";
            return;
        }

        ref readonly var id = ref runtime.Data.BuildingIdentity;
        ref readonly var profile = ref runtime.Data.BuildingProfile;
        ref readonly var errand = ref session.Quests.Slots.TavernErrands[slotIdx];
        var ctx = textContexts.BuildErrandContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName, in errand);
        var offerTextId = QuestRules.TextErrandOfferBase + Math.Clamp((int)errand.Header.Stage, 0, 5);
        var fallback = $"A patron offers an errand in {geo.Location.LocationName} paying "
            + $"{errand.Endpoints.RewardGold} gold upon completion. Accept?";
        var offerBody = textContexts.ExpandWrappedTemplateOrFallback(offerTextId, ctx, fallback);
        var offerOpts = content.Catalog.Tables.Domains.UiScreens.ShopUi.QuestOfferOptions;
        runtime.BeginYesNo(
            ShopYesNoPurpose.AcceptTavernErrand,
            slotIdx,
            string.Empty,
            offerBody,
            offerOpts.Length > 0 ? offerOpts[0] : "Yes",
            offerOpts.Length > 1 ? offerOpts[1] : "No",
            null);
    }

    /// <summary>Checks for and launches an active Artifact Quest informant encounter in the current tavern.</summary>
    public bool TryHandleArtifactInformant()
    {
        if ((session.State.Flags.GameFlags & QuestRules.GameFlagDisableTalkQuests) != 0)
            return false;

        ref readonly var art = ref session.Quests.ArtifactQuest;
        ref readonly var id = ref runtime.Data.BuildingIdentity;
        ref readonly var profile = ref runtime.Data.BuildingProfile;

        if (!art.IsActive || art.IsTold)
            return false;

        var rawTalkerId = ShopContextSeedRules.ComputeBuildingRawTalkerId(session.Geography, id.BuildingIndex);

        if (QuestRules.DecodeTalkerId(rawTalkerId) != art.InformantTalkerId)
            return false;

        var personality = session.Player.Attributes.Attrs256[(int)PlayerAttribute.Personality];
        var infRes = quests.Informant.BeginInformantTalk(
            rawTalkerId,
            session.Clock.TotalMinutes,
            personality,
            session.State.Flags.GameFlags);

        if (infRes.Outcome == InformantTalkOutcome.NeedHaggle)
        {
            StartInformantHaggle(in infRes, personality, art.Step, in id, in profile);
            return true;
        }

        if (infRes.Outcome == InformantTalkOutcome.NeedPaidConfirm)
        {
            var ctx = textContexts.BuildArtifactContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName);
            runtime.Submodals.YesNo.AuxText = ResolveInformantMapDungeonName(ctx);
            var prompt = ResolveInformantPaidLine(0, ctx)
                ?? $"The informant still asks {infRes.Price} gold for the location of the artifact map. Will you pay now?";
            runtime.BeginYesNo(
                ShopYesNoPurpose.InformantPaidChoice,
                infRes.Price,
                "ARTIFACT INFORMANT",
                prompt,
                "Pay Gold",
                "Refuse",
                "Leave");
            return true;
        }

        return false;
    }

    /// <summary>Commits the player's Pay / Refuse / Leave choice for a returning artifact informant.</summary>
    public void CommitInformantPaidChoice(int choice)
    {
        ref readonly var yn = ref runtime.Submodals.YesNo;
        var infRes = quests.Informant.ResolveInformantPaidChoice(
            choice,
            session.Clock.TotalMinutes,
            session.ActiveCityData,
            yn.AuxText,
            AppendInformantRevealLogbook,
            out var updatedCityData);

        if (updatedCityData != null)
            session.SetActiveCityData(updatedCityData);

        if (infRes.Outcome == InformantTalkOutcome.DealAccepted)
        {
            runtime.Data.Nav.StatusMessage = "The informant marks the hidden Map Dungeon on your map! Check your logbook.";
            return;
        }

        if (infRes.Outcome == InformantTalkOutcome.NotEnoughGold)
        {
            runtime.Data.Nav.StatusMessage = string.IsNullOrWhiteSpace(infRes.NoticeMessage)
                ? "You do not have enough gold."
                : infRes.NoticeMessage;
            return;
        }

        runtime.Data.Nav.StatusMessage = "You part ways with the informant.";
    }

    /// <summary>Commits acceptance or refusal of a proposed tavern errand.</summary>
    public void CommitAcceptErrand(int slotIdx, int choice)
    {
        if (choice == 0)
            AcceptErrandOffer(slotIdx);
        else DeclineErrandOffer(slotIdx);
    }

    private void AcceptErrandOffer(int slotIdx)
    {
        ref readonly var id = ref runtime.Data.BuildingIdentity;
        ref readonly var profile = ref runtime.Data.BuildingProfile;
        var outcome = quests.SideQuests.Errands.AcceptTavernErrand(
            slotIdx,
            session.Geography.Location.ProvinceIndex,
            session.Clock.TotalMinutes,
            session.ActiveCityData,
            out var acceptTextId,
            out var logTextId);

        if (outcome != QuestOfferOutcome.Accepted)
        {
            contextLoader.ContinueEntryQuestTalkOrFinishProfileRoll();
            runtime.Data.Nav.StatusMessage = "Could not accept errand.";
            return;
        }

        ref readonly var errand = ref session.Quests.Slots.TavernErrands[slotIdx];

        if (errand.Header.Stage == QuestStage.Escort)
        {
            session.Player.Hud.HudPortraitDirty = true;
            runtime.Flags.HudDirtyOnExit = true;
        }

        var ctx = textContexts.BuildErrandContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName, in errand);
        var acceptBody = textContexts.ExpandWrappedTemplateOrFallback(
            acceptTextId, ctx, "Errand accepted! Details recorded in your logbook.");
        contextLoader.Transitions.DissolveMessageBoxIn(
            acceptBody,
            QuestRules.DefaultQuestTextColor,
            false,
            () =>
            {
                if (logTextId != 0)
                    textContexts.AppendExpandedLogbookEntry(logTextId, ctx);

                contextLoader.ContinueEntryQuestTalkOrFinishProfileRoll();
            });
    }

    private void DeclineErrandOffer(int slotIdx)
    {
        ref readonly var id = ref runtime.Data.BuildingIdentity;
        ref readonly var profile = ref runtime.Data.BuildingProfile;
        var refusalCtx = (uint)slotIdx < QuestRules.QuestSlotCount
            ? textContexts.BuildErrandContext(
                id.ShopKind, profile.BuildingTitle, profile.MerchantName, in session.Quests.Slots.TavernErrands[slotIdx])
            : textContexts.BuildShopContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName, null);
        quests.SideQuests.Errands.DeclineTavernErrand(slotIdx, out var refusalTextId);
        var refusalBody = textContexts.ExpandWrappedTemplateOrFallback(refusalTextId, refusalCtx, "You decline the errand.");
        contextLoader.Transitions.DissolveMessageBoxIn(
            refusalBody, QuestRules.DefaultQuestTextColor, false, contextLoader.ContinueEntryQuestTalkOrFinishProfileRoll);
    }

    private void StartInformantHaggle(
        in InformantTalkResult infRes, byte personality, byte artStep,
        in ShopBuildingIdentityState id, in ShopBuildingProfileState profile)
    {
        var ctx = textContexts.BuildArtifactContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName);
        runtime.Data.HaggleModal.InformantDungeonName = ResolveInformantMapDungeonName(ctx);
        haggleController.BeginHaggle(
            ShopHagglePurpose.TavernInformant, 0, 1,
            new(
                (HaggleMode)infRes.Haggle.Mode, infRes.Price,
                new(infRes.Haggle.Quality, infRes.Haggle.Mood, personality, 0, WorldGeography.BuildingKindTavern),
                new(profile.MerchantName, "Artifact Map", 0, null, artStep, ctx),
                false, true),
            "Artifact Informant");
    }

    private string ResolveInformantMapDungeonName(TextExpansionContext ctx)
    {
        if (content.IsLoaded)
        {
            var expanded = session.TextEngine.ExpandMacros("%amn", ctx, session.Rng);

            if (!string.IsNullOrWhiteSpace(expanded))
                return expanded;
        }

        return "Ancient Map Vault";
    }

    private string? ResolveInformantPaidLine(byte row, TextExpansionContext ctx)
    {
        if (!content.IsLoaded || !content.Archive.TryReadAllBytes("ARTFACT2.DAT", out var bytes))
            return null;

        var lineIndex = quests.Informant.SelectInformantLineIndex(row, false, bytes);
        var rawTemplate = HaggleRules.SkipCStrings(bytes, lineIndex);

        if (string.IsNullOrWhiteSpace(rawTemplate))
            return null;

        var expanded = session.TextEngine.ExpandMacros(rawTemplate, ctx, session.Rng);
        return HaggleRules.CleanAndWrapText(expanded, HaggleRules.DefaultWrapWidth);
    }

    private void AppendInformantRevealLogbook()
    {
        ref readonly var id = ref runtime.Data.BuildingIdentity;
        ref readonly var profile = ref runtime.Data.BuildingProfile;
        var ctx = textContexts.BuildArtifactContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName);
        textContexts.AppendExpandedLogbookEntry(MainQuestCatalog.InformantRevealLogTextId, ctx);
    }
}
