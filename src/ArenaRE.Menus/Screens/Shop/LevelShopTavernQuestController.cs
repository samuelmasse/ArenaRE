namespace ArenaRE;

/// <summary>Handles Tavern rumors, artifact informants, and tavern errand generation/acceptance.</summary>
[Level]
public class LevelShopTavernQuestController(
    AppArenaContent content,
    AppAudio audio,
    WorldSession session,
    WorldShopQuestBundle quests,
    WorldShopTextContexts textContexts,
    LevelShopRuntime runtime,
    LevelShopContextLoader contextLoader,
    LevelShopHaggleController haggleController)
{
    /// <summary>Resolves artifact informant dialogue, new artifact rumors, or general Tamriel tavern rumors.</summary>
    public void RunRumorsOrInformant()
    {
        if (TryHandleArtifactInformant())
            return;

        if (TryOfferArtifactRumor())
            return;

        ref readonly var id = ref runtime.Data.BuildingIdentity;
        ref readonly var profile = ref runtime.Data.BuildingProfile;
        var generalCtx = textContexts.BuildShopContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName, null);
        runtime.Data.Nav.StatusMessage = textContexts.ExpandTemplateOrFallback(
            0x00B9,
            generalCtx,
            $"{profile.MerchantName} leans in: 'Travelers along the roads speak of strange omens across Tamriel.'");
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
        var dir = geo.BuildCityBuildingDirectory();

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

    /// <summary>Commits the player's Pay / Refuse / Leave choice for a returning artifact informant.</summary>
    public void CommitInformantPaidChoice(int choice)
    {
        ref readonly var yn = ref runtime.Submodals.YesNo;
        var infRes = quests.Informant.ResolveInformantPaidChoice(
            choice,
            session.Clock.TotalMinutes,
            session.ActiveCityData,
            yn.AuxText,
            out var updatedCityData);

        if (updatedCityData != null)
            session.SetActiveCityData(updatedCityData);

        if (infRes.Outcome == InformantTalkOutcome.DealAccepted)
        {
            if (infRes.LogTextId.HasValue)
            {
                ref readonly var id = ref runtime.Data.BuildingIdentity;
                ref readonly var profile = ref runtime.Data.BuildingProfile;
                var ctx = textContexts.BuildArtifactContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName);
                textContexts.AppendExpandedLogbookEntry(infRes.LogTextId.Value, ctx);
            }

            audio.PlaySfx("FANFARE1.VOC", 0.9f, 0f);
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
        ref readonly var id = ref runtime.Data.BuildingIdentity;
        ref readonly var profile = ref runtime.Data.BuildingProfile;

        if (choice == 0)
        {
            var outcome = quests.SideQuests.Errands.AcceptTavernErrand(
                slotIdx,
                session.Geography.Location.ProvinceIndex,
                session.Clock.TotalMinutes,
                session.ActiveCityData,
                out var acceptTextId,
                out var logTextId);

            if (outcome == QuestOfferOutcome.Accepted)
            {
                ref readonly var errand = ref session.Quests.Slots.TavernErrands[slotIdx];

                if (errand.Header.Stage == QuestStage.Escort)
                {
                    session.Player.Hud.HudPortraitDirty = true;
                    runtime.Flags.HudDirtyOnExit = true;
                }

                var ctx = textContexts.BuildErrandContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName, in errand);
                var acceptBody = textContexts.ExpandWrappedTemplateOrFallback(
                    acceptTextId,
                    ctx,
                    "Errand accepted! Details recorded in your logbook.");
                contextLoader.Transitions.DissolveMessageBoxIn(
                    acceptBody,
                    QuestRules.DefaultQuestTextColor,
                    false,
                    () =>
                    {
                        if (logTextId != 0)
                            textContexts.AppendExpandedLogbookEntry(logTextId, ctx);

                        contextLoader.FinishEntryTavernProfileRoll();
                    });
                return;
            }

            contextLoader.FinishEntryTavernProfileRoll();
            runtime.Data.Nav.StatusMessage = "Could not accept errand.";
            return;
        }

        quests.SideQuests.Errands.DeclineTavernErrand(slotIdx, out var refusalTextId);
        var shopCtx = textContexts.BuildShopContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName, null);
        var refusalBody = textContexts.ExpandWrappedTemplateOrFallback(refusalTextId, shopCtx, "You decline the errand.");
        contextLoader.Transitions.DissolveMessageBoxIn(
            refusalBody,
            QuestRules.DefaultQuestTextColor,
            false,
            contextLoader.FinishEntryTavernProfileRoll);
    }

    private bool TryHandleArtifactInformant()
    {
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

        if (infRes.Outcome == InformantTalkOutcome.Expired)
        {
            runtime.Data.Nav.StatusMessage = "The informant you were seeking has already moved on.";
            return true;
        }

        if (infRes.Outcome == InformantTalkOutcome.NeedHaggle)
        {
            StartInformantHaggle(in infRes, personality, art.Step, in id, in profile);
            return true;
        }

        if (infRes.Outcome == InformantTalkOutcome.NeedPaidConfirm)
        {
            var ctx = textContexts.BuildArtifactContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName);
            runtime.Submodals.YesNo.AuxText = textContexts.ExpandTemplateOrFallback(0x01F6, ctx, "Ancient Map Vault");
            runtime.BeginYesNo(
                ShopYesNoPurpose.InformantPaidChoice,
                infRes.Price,
                "ARTIFACT INFORMANT",
                $"The informant still asks {infRes.Price} gold for the location of the artifact map. Will you pay now?",
                "Pay Gold",
                "Refuse",
                "Leave");
            return true;
        }

        return false;
    }

    private void StartInformantHaggle(
        in InformantTalkResult infRes,
        byte personality,
        byte artStep,
        in ShopBuildingIdentityState id,
        in ShopBuildingProfileState profile)
    {
        var ctx = textContexts.BuildArtifactContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName);
        runtime.Data.HaggleModal.InformantDungeonName = textContexts.ExpandTemplateOrFallback(0x01F6, ctx, "Ancient Map Vault");
        haggleController.BeginHaggle(
            ShopHagglePurpose.TavernInformant,
            0,
            1,
            new(
                (HaggleMode)infRes.Haggle.Mode,
                infRes.Price,
                new(infRes.Haggle.Quality, infRes.Haggle.Mood, personality, 0, WorldGeography.BuildingKindTavern),
                new(profile.MerchantName, "Artifact Map", 0, null, artStep, ctx),
                false,
                false),
            "Artifact Informant");
    }

    private bool TryOfferArtifactRumor()
    {
        if (!content.IsLoaded)
            return false;

        var geo = session.Geography;
        ref readonly var id = ref runtime.Data.BuildingIdentity;
        ref readonly var profile = ref runtime.Data.BuildingProfile;
        var dir = geo.BuildCityBuildingDirectory();
        var tavernRecords = dir.Taverns.Count > 0 ? dir.Taverns.ToArray() : [id.ShopSeed];
        var classes = content.Catalog.Characters.Classes;
        var classDef = classes[Math.Clamp(session.Player.Identity.ClassIndex, 0, classes.Count - 1)];

        if (!quests.Artifacts.TryOfferArtifactQuest(
            geo.Location.ProvinceIndex,
            session.Clock.TotalMinutes,
            tavernRecords,
            classDef))
        {
            return false;
        }

        var ctx = textContexts.BuildArtifactContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName);
        var artRumorId = 0x00CC + (session.Quests.ArtifactQuest.Step % 3);
        runtime.Data.Nav.StatusMessage = textContexts.ExpandTemplateOrFallback(
            artRumorId,
            ctx,
            "A hushed patron whispers rumors of a legendary artifact hidden within this province...");
        return true;
    }
}
