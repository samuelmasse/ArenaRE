namespace ArenaRE;

/// <summary>Orchestrates shop visit initialization, entry quest talks, quest turn-ins, and deferred tavern rolls.</summary>
[Level]
public class LevelShopContextLoader(
    WorldSession session,
    WorldShopServices shops,
    WorldShopQuestBundle quests,
    WorldShopTextContexts textContexts,
    LevelShopRuntime runtime,
    LevelShopTransitions transitions,
    LevelShopBuildingInitializer initializer)
{
    private int remainingEntryTalkPasses;

    /// <summary>Gets the shop transition controller for modal dissolves and level returns.</summary>
    public LevelShopTransitions Transitions => transitions;

    /// <summary>Populates building context, generates building stock, and resolves entry greetings.</summary>
    public void InitializeForVisit()
    {
        remainingEntryTalkPasses = 0;
        initializer.InitializeBuildingVisit();
    }

    /// <summary>Executes classic shop-entry quest talks, turn-ins, and deferred tavern profile rolling after the entry hold.</summary>
    public void BeginEntryQuestTalkIfPending()
    {
        if (TryHandleMainQuestInShop())
            return;

        RunEntrySideQuestTalks();
    }

    private void RunEntrySideQuestTalks()
    {
        ref readonly var id = ref runtime.Data.BuildingIdentity;

        if ((session.State.Flags.GameFlags & QuestRules.GameFlagDisableTalkQuests) != 0
            || id.ShopKind == ArenaShopKind.Palace)
        {
            remainingEntryTalkPasses = 0;
            FinishEntryTavernProfileRoll();
            return;
        }

        var geo = session.Geography;
        var rawTalkerId = ShopContextSeedRules.ComputeBuildingRawTalkerId(geo, id.BuildingIndex);
        session.Quests.Slots.QuestQueue.Clear();

        if (id.ShopKind == ArenaShopKind.Tavern)
            quests.SideQuests.Errands.QueueTavernErrandOffers(rawTalkerId);

        var turnIns = quests.SideQuests.TurnIn.AdvanceActiveQuests(
            (byte)geo.Location.LocationId,
            id.BuildingKind,
            rawTalkerId,
            session.Clock.TotalMinutes,
            session.ActiveCityData);
        MarkHudDirtyForCompletedFaces(turnIns);

        remainingEntryTalkPasses = id.ShopKind == ArenaShopKind.Tavern ? 2 : 1;
        ContinueEntryQuestTalkOrFinishProfileRoll();
    }

    private bool TryHandleMainQuestInShop()
    {
        ref readonly var id = ref runtime.Data.BuildingIdentity;

        if (id.ShopKind is not (ArenaShopKind.MagesGuild or ArenaShopKind.Temple))
            return false;

        var geo = session.Geography;
        ref readonly var profile = ref runtime.Data.BuildingProfile;
        var templeName = id.ShopKind == ArenaShopKind.Temple ? profile.BuildingTitle : null;

        if (!quests.MainQuest.IsAtMainQuestContact(
                geo.Location.ProvinceIndex, geo.Location.LocationName, id.BuildingKind, templeName))
        {
            return false;
        }

        var contactRes = quests.MainQuest.HandleMainQuestPersonMet(
            id.BuildingKind, session.ActiveCityData, out var updatedCityData);

        if (updatedCityData != null)
            session.SetActiveCityData(updatedCityData);

        if (!contactRes.TextId.HasValue || contactRes.RequiresYesNo)
            return false;

        var ctx = textContexts.BuildMainQuestContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName, contactRes.Stage);
        ctx.World.CityRulerSeed = geo.Place.LocationNameSeed != 0 ? geo.Place.LocationNameSeed : geo.Location.LocationSeed;
        var expanded = session.TextEngine.GetRandomExpandedText(contactRes.TextId.Value, session.Rng, ctx);
        var wrapped = TextFormattingRules.WrapDosText(expanded, TextFormattingRules.DefaultWrapWidth);
        transitions.DissolveMessageBoxIn(wrapped, QuestRules.DefaultQuestTextColor, false, RunEntrySideQuestTalks);
        return true;
    }

    /// <summary>Processes any remaining queued shop-entry quest talk pass before rolling the tavern profile.</summary>
    public void ContinueEntryQuestTalkOrFinishProfileRoll()
    {
        ref readonly var id = ref runtime.Data.BuildingIdentity;
        var geo = session.Geography;

        while (remainingEntryTalkPasses > 0)
        {
            remainingEntryTalkPasses--;
            var outcome = quests.SideQuests.TalkQueue.ProcessQueuedQuestTalk(
                ArenaAreaKind.Interior,
                id.BuildingKind,
                (byte)geo.Location.LocationId,
                id.ShopKind == ArenaShopKind.Tavern,
                null,
                out var msgId,
                out var entry);

            if (outcome == QuestTalkOutcome.ShowedMessage && msgId.HasValue && entry.HasValue)
            {
                ShowQueuedQuestMessage(msgId.Value, entry.Value);
                return;
            }

            if (outcome == QuestTalkOutcome.OfferAccepted && msgId.HasValue && entry.HasValue && entry.Value.IsErrand)
            {
                ShowTavernErrandIntro(entry.Value.SlotIndex, msgId.Value);
                return;
            }
        }

        FinishEntryTavernProfileRoll();
    }

    /// <summary>Runs deferred tavern shop-profile rolling after entry quest dialogue completes.</summary>
    public void FinishEntryTavernProfileRoll()
    {
        if (!runtime.Flags.PendingTavernProfileRoll)
            return;

        runtime.Flags.PendingTavernProfileRoll = false;
        runtime.Data.BuildingProfile.ShopProfile = shops.Rolls.RollShopProfile(
            WorldGeography.BuildingKindTavern,
            runtime.Data.BuildingIdentity.CityType);
    }

    /// <summary>Checks and completes any active radiant or errand quest turn-ins for the current building.</summary>
    public bool TryHandleQuestTurnIn(out string message)
    {
        var geo = session.Geography;
        ref readonly var id = ref runtime.Data.BuildingIdentity;
        var rawTalkerId = ShopContextSeedRules.ComputeBuildingRawTalkerId(geo, id.BuildingIndex);
        var results = quests.SideQuests.TurnIn.AdvanceActiveQuests(
            (byte)geo.Location.LocationId,
            id.BuildingKind,
            rawTalkerId,
            session.Clock.TotalMinutes,
            session.ActiveCityData);

        if (results.Count == 0)
        {
            message = string.Empty;
            return false;
        }

        MarkHudDirtyForCompletedFaces(results);
        var first = results[0];
        var ctx = BuildQuestRecordContext(first.IsErrand, first.SlotIndex);
        ctx.Quest.Header.RewardGold = first.Reward.RewardGold;
        ctx.Quest.Header.BonusGold = first.Reward.BonusGold;

        var bonusText = first.Reward.BonusGold > 0 ? $" (+{first.Reward.BonusGold} bonus)" : string.Empty;
        var fallback = first.MidpointReachedOnly
            ? "You have delivered the charge. Return to your patron for your reward!"
            : $"Quest complete! Received {first.Reward.RewardGold} gold{bonusText}.";
        message = textContexts.ExpandTemplateOrFallback(first.CompletionTextId, ctx, fallback);
        return true;
    }

    private void ShowQueuedQuestMessage(ushort textId, QueuedQuestEntry entry)
    {
        var ctx = BuildQuestRecordContext(entry.IsErrand, entry.SlotIndex);
        var body = textContexts.ExpandWrappedTemplateOrFallback(textId, ctx, "Quest complete!");
        transitions.DissolveMessageBoxIn(body, QuestRules.DefaultQuestTextColor, false, ContinueEntryQuestTalkOrFinishProfileRoll);
    }

    private void ShowTavernErrandIntro(int slotIndex, ushort offerTextId)
    {
        var ctx = BuildQuestRecordContext(true, slotIndex);
        var intro = textContexts.ExpandWrappedTemplateOrFallback(
            QuestRules.TavernOfferIntroTextId,
            ctx,
            "Before you reach the bar, someone pulls you aside.");
        transitions.DissolveMessageBoxIn(
            intro,
            QuestRules.DefaultQuestTextColor,
            false,
            () => PresentEntryErrandOffer(slotIndex, offerTextId));
    }

    private void PresentEntryErrandOffer(int slotIndex, ushort offerTextId)
    {
        var ctx = BuildQuestRecordContext(true, slotIndex);
        var offer = textContexts.ExpandWrappedTemplateOrFallback(offerTextId, ctx, "Can you help me?");
        var offerOpts = textContexts.ShopUi.QuestOfferOptions;
        runtime.BeginYesNo(
            ShopYesNoPurpose.AcceptTavernErrand,
            slotIndex,
            string.Empty,
            offer,
            offerOpts.Length > 0 ? offerOpts[0] : "Yes",
            offerOpts.Length > 1 ? offerOpts[1] : "No",
            null);
    }

    private TextExpansionContext BuildQuestRecordContext(bool isErrand, int slotIndex)
    {
        ref readonly var id = ref runtime.Data.BuildingIdentity;
        ref readonly var profile = ref runtime.Data.BuildingProfile;

        if ((uint)slotIndex < QuestRules.QuestSlotCount)
        {
            if (isErrand)
            {
                ref readonly var errand = ref session.Quests.Slots.TavernErrands[slotIndex];
                return textContexts.BuildErrandContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName, in errand);
            }

            ref readonly var pq = ref session.Quests.Slots.PalaceQuests[slotIndex];
            return textContexts.BuildPalaceQuestContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName, in pq);
        }

        return textContexts.BuildShopContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName, null);
    }

    private void MarkHudDirtyForCompletedFaces(IReadOnlyList<QuestTurnInResult> turnIns)
    {
        for (var i = 0; i < turnIns.Count; i++)
        {
            var r = turnIns[i];

            if (!r.MidpointReachedOnly && r.Stage is QuestStage.Escort or QuestStage.Fetch or QuestStage.Rescue)
            {
                runtime.Flags.HudDirtyOnExit = true;
                session.Player.Hud.HudPortraitDirty = true;
            }
        }
    }
}
