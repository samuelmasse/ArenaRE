namespace ArenaRE;

/// <summary>Handles Imperial Palace audiences, provincial palace commissions, and main-quest building contacts.</summary>
[Level]
public class LevelShopPalaceController(
    WorldSession session,
    WorldCityQuestDirectory cityQuestDirectory,
    WorldShopQuestBundle quests,
    WorldShopTextContexts textContexts,
    LevelShopRuntime runtime,
    LevelShopTransitions transitions,
    LevelShopContextLoader contextLoader)
{
    /// <summary>Executes a chosen Palace stacked menu option.</summary>
    public void ExecuteMenuAction(string label)
    {
        if (session.Geography.Location.ProvinceIndex == 8)
        {
            ExecuteImperialPalaceAudience();
            return;
        }

        if (label == "Audience / Work")
            RunProvincialPalaceWork();
    }

    /// <summary>Triggers dialogue or an offer from a Staff of Chaos main-quest building contact.</summary>
    public void RunMainQuestContact()
    {
        ref readonly var id = ref runtime.Data.BuildingIdentity;
        ref readonly var profile = ref runtime.Data.BuildingProfile;
        var contactRes = quests.MainQuest.HandleMainQuestPersonMet(
            id.BuildingKind,
            session.ActiveCityData,
            out var updatedCityData);
        ApplyUpdatedCityDataAndMainQuestLog(contactRes, updatedCityData);

        var ctx = textContexts.BuildMainQuestContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName, contactRes.Stage);

        if (contactRes.RequiresYesNo && contactRes.TextId.HasValue)
        {
            var body = textContexts.ExpandTemplateOrFallback(
                contactRes.TextId.Value,
                ctx,
                "Our sage knows where a piece of the Staff of Chaos lies, if you first recover a hidden clue for us. Will you accept?");
            runtime.BeginYesNo(ShopYesNoPurpose.MainQuestOffer, contactRes.Stage, "MAIN QUEST CONTACT", body, "Yes", "No", null);
            return;
        }

        if (contactRes.TextId.HasValue)
        {
            runtime.Data.Nav.StatusMessage = textContexts.ExpandTemplateOrFallback(
                contactRes.TextId.Value,
                ctx,
                "The contact shares crucial guidance on your quest for the Staff of Chaos.");

            return;
        }

        runtime.Data.Nav.StatusMessage = !string.IsNullOrWhiteSpace(contactRes.AlreadyMetMessage)
            ? contactRes.AlreadyMetMessage
            : "We have already shared all that we know of the Staff of Chaos.";
    }

    /// <summary>Commits acceptance or refusal of a main-quest contact offer.</summary>
    public void CommitMainQuestOffer(int choice)
    {
        var accepted = choice == 0;
        var resolved = quests.MainQuest.ResolveMainQuestOfferDecision(accepted, session.ActiveCityData, out var updatedCityData);
        ApplyUpdatedCityDataAndMainQuestLog(resolved, updatedCityData);

        ref readonly var id = ref runtime.Data.BuildingIdentity;
        ref readonly var profile = ref runtime.Data.BuildingProfile;
        var ctx = textContexts.BuildMainQuestContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName, resolved.Stage);
        runtime.Data.Nav.StatusMessage = resolved.TextId.HasValue
            ? textContexts.ExpandTemplateOrFallback(
                resolved.TextId.Value,
                ctx,
                accepted ? "Your quest has been inscribed in your logbook." : "Return whenever you are ready.")
            : (accepted ? "Quest accepted! Check your logbook and map." : "You decline for now.");
    }

    /// <summary>Commits acceptance or refusal of a provincial palace radiant quest commission.</summary>
    public void CommitAcceptPalaceQuest(int slotIdx, int choice)
    {
        ref readonly var id = ref runtime.Data.BuildingIdentity;
        ref readonly var profile = ref runtime.Data.BuildingProfile;

        if (choice == 0)
        {
            AcceptPreparedPalaceQuest(slotIdx, in id, in profile);
            return;
        }

        quests.SideQuests.Palace.DeclinePalaceQuest(slotIdx, true, out var refusalTextId);
        var shopCtx = textContexts.BuildShopContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName, null);
        runtime.Data.Nav.StatusMessage = textContexts.ExpandTemplateOrFallback(
            refusalTextId,
            shopCtx,
            "You respectfully decline the royal commission.");
    }

    private void ExecuteImperialPalaceAudience()
    {
        var gate = session.Quests.EvaluateEmperorPalaceGate();

        if (gate == EmperorPalaceGateOutcome.Busy)
        {
            runtime.Data.Nav.StatusMessage = textContexts.ShopUi.Messages.EmperorBusy;
            return;
        }

        if (gate == EmperorPalaceGateOutcome.PostVictory)
        {
            runtime.Data.Nav.StatusMessage = "Tamriel celebrates your victory, Eternal Champion!";
            return;
        }

        var audience = quests.MainQuest.BeginEmperorAudience();

        if (audience.Outcome != EmperorPalaceGateOutcome.BeginAudience)
            return;

        var geo = session.Geography;
        geo.Location.AreaKind = audience.TargetAreaKind;
        geo.Location.ActiveMifName = string.IsNullOrWhiteSpace(audience.NextMifTemplate) ? "IMPPAL.MIF" : audience.NextMifTemplate;
        geo.Place.CurrentFloorLevel = 0;
        geo.Place.BuildingKind = 0;
        geo.Place.ActiveBuildingIndex = -1;
        geo.Place.IsBrokenIn = false;
        geo.Location.LocationName = "Imperial Palace";

        var visionReq = VisionRequest.CreateEmperorAudience(
            false,
            audience.IntroMovieAsset,
            audience.VisionMovieAsset,
            audience.CutsceneMusicAsset,
            audience.VisionTextId,
            audience.VisionTextColor);
        transitions.FadeOutToVision(visionReq);
    }

    private void RunProvincialPalaceWork()
    {
        if (contextLoader.TryHandleQuestTurnIn(out var turnInMessage))
        {
            runtime.Data.Nav.StatusMessage = turnInMessage;
            return;
        }

        var geo = session.Geography;
        ref readonly var id = ref runtime.Data.BuildingIdentity;
        ref readonly var profile = ref runtime.Data.BuildingProfile;

        var failedSlot = session.Quests.Slots.FindFailedQuestAt(QuestRules.WildcardStage, (byte)geo.Location.LocationId, false);

        if (failedSlot >= 0)
        {
            ref var failedRec = ref session.Quests.Slots.PalaceQuests[failedSlot];
            var ctx = textContexts.BuildPalaceQuestContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName, in failedRec);
            var scoldId = 0x002E + Math.Clamp((int)failedRec.Header.Stage, 0, 6);
            failedRec.Header.Kind = QuestKind.Free;
            runtime.Data.Nav.StatusMessage = textContexts.ExpandTemplateOrFallback(
                scoldId,
                ctx,
                "The court scolds you harshly for failing your previous charge.");
            return;
        }

        TryOfferNewPalaceQuest(geo, in id, in profile);
    }

    private void TryOfferNewPalaceQuest(
        WorldGeography geo,
        in ShopBuildingIdentityState id,
        in ShopBuildingProfileState profile)
    {
        if (!quests.SideQuests.PalaceGenerator.TryGeneratePalaceQuest(
            geo.Location.ProvinceIndex,
            (byte)geo.Location.LocationId,
            geo.Location.LocationSeed,
            geo.Location.LocationKind,
            session.Clock.TotalMinutes,
            (byte)session.Player.Identity.Level,
            session.Player.Identity.ClassIndex,
            session.ActiveCityData,
            _ => cityQuestDirectory.ResolveCityBuildingDirectory(),
            out var slotIdx))
        {
            var shopCtx = textContexts.BuildShopContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName, null);
            runtime.Data.Nav.StatusMessage = textContexts.ExpandTemplateOrFallback(
                0x002C,
                shopCtx,
                "The court has no tasks to offer you at this time.");
            return;
        }

        PrepareAndPresentPalaceOffer(slotIdx, geo, in id, in profile);
    }

    private void PrepareAndPresentPalaceOffer(
        int slotIdx,
        WorldGeography geo,
        in ShopBuildingIdentityState id,
        in ShopBuildingProfileState profile)
    {
        ref readonly var rec = ref session.Quests.Slots.PalaceQuests[slotIdx];
        var questCtx = textContexts.BuildPalaceQuestContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName, in rec);
        var dungeonName = quests.SideQuests.TextBinder.ExpandPersonDungeonName(slotIdx, questCtx);

        if (!quests.SideQuests.Palace.PreparePalaceQuestOffer(
            slotIdx,
            geo.Location.ProvinceIndex,
            ShopContextSeedRules.GetCurrentCityWorldPosition(session),
            (byte)session.Player.Identity.Level,
            session.Player.Identity.ClassIndex,
            session.ActiveCityData,
            dungeonName))
        {
            quests.SideQuests.Palace.DeclinePalaceQuest(slotIdx, true, out _);
            runtime.Data.Nav.StatusMessage = "The ruler's council decides against issuing a commission today.";
            return;
        }

        ref readonly var prepared = ref session.Quests.Slots.PalaceQuests[slotIdx];
        questCtx = textContexts.BuildPalaceQuestContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName, in prepared);
        questCtx.Quest.Text.TargetAreaName = dungeonName;
        runtime.Submodals.YesNo.AuxText = dungeonName;

        var offerId = 0x0005 + Math.Clamp((int)prepared.Header.Stage, 0, 6);
        var fallback = $"The royal court offers a quest ({prepared.Header.Stage}) paying "
            + $"{prepared.Endpoints.RewardGold} gold. Do you accept?";
        var offerText = textContexts.ExpandTemplateOrFallback(offerId, questCtx, fallback);
        var offerOpts = textContexts.ShopUi.QuestOfferOptions;
        runtime.BeginYesNo(
            ShopYesNoPurpose.AcceptPalaceQuest,
            slotIdx,
            "ROYAL COMMISSION",
            offerText,
            offerOpts.Length > 0 ? offerOpts[0] : "Yes",
            offerOpts.Length > 1 ? offerOpts[1] : "No",
            null);
    }

    private void AcceptPreparedPalaceQuest(
        int slotIdx,
        in ShopBuildingIdentityState id,
        in ShopBuildingProfileState profile)
    {
        var auxText = runtime.Submodals.YesNo.AuxText;
        var outcome = quests.SideQuests.Palace.AcceptPalaceQuest(
            slotIdx,
            session.Geography.Location.ProvinceIndex,
            ShopContextSeedRules.GetCurrentCityWorldPosition(session),
            (byte)session.Player.Identity.Level,
            session.Player.Identity.ClassIndex,
            session.Clock.TotalMinutes,
            session.ActiveCityData,
            auxText,
            out var updatedCityData,
            out var acceptTextId,
            out var logTextId);

        if (updatedCityData != null)
            session.SetActiveCityData(updatedCityData);

        if (outcome != QuestOfferOutcome.Accepted)
        {
            runtime.Data.Nav.StatusMessage = "Could not accept the royal commission.";
            return;
        }

        ref readonly var rec = ref session.Quests.Slots.PalaceQuests[slotIdx];
        var ctx = textContexts.BuildPalaceQuestContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName, in rec);
        ctx.Quest.Text.TargetAreaName = auxText;
        runtime.Data.Nav.StatusMessage = textContexts.ExpandTemplateOrFallback(
            acceptTextId,
            ctx,
            "Commission accepted! Details inscribed in your logbook.");

        if (logTextId != 0)
            textContexts.AppendExpandedLogbookEntry(logTextId, ctx);
    }

    private void ApplyUpdatedCityDataAndMainQuestLog(MainQuestContactResult res, CityDataTable? updatedCityData)
    {
        if (updatedCityData != null)
            session.SetActiveCityData(updatedCityData);

        if (res.LogTextId.HasValue)
        {
            ref readonly var id = ref runtime.Data.BuildingIdentity;
            ref readonly var profile = ref runtime.Data.BuildingProfile;
            var ctx = textContexts.BuildMainQuestContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName, res.Stage);
            textContexts.AppendExpandedLogbookEntry(res.LogTextId.Value, ctx);
        }
    }
}
