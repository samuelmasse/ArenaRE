namespace ArenaRE;

/// <summary>Initializes deterministic building seeds, merchant names, stock catalogs, greetings, and quest turn-ins on shop load.</summary>
[Level]
public class LevelShopContextLoader(
    AppArenaContent content,
    LevelShopTransitions transitions,
    WorldSession session,
    WorldShopServices shops,
    WorldShopQuestBundle quests,
    WorldShopTextContexts textContexts,
    LevelShopRuntime runtime)
{
    private int remainingEntryTalkPasses;

    private ShopUiCatalog ShopUi => content.Catalog.Tables.Domains.UiScreens.ShopUi;

    /// <summary>Gets the shop transition controller for modal dissolves and level returns.</summary>
    public LevelShopTransitions Transitions => transitions;

    /// <summary>Populates building context, generates building stock, and resolves entry greetings.</summary>
    public void InitializeForVisit()
    {
        remainingEntryTalkPasses = 0;
        InitializeBuildingContext();
        InitializeBuildingStock();
        ResolveEntryGreetings();
    }

    /// <summary>Executes classic shop-entry quest talks, turn-ins, and deferred tavern profile rolling after the entry hold.</summary>
    public void BeginEntryQuestTalkIfPending()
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
        ref readonly var profile = ref runtime.Data.BuildingProfile;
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

    private void InitializeBuildingContext()
    {
        var geo = session.Geography;
        ref var id = ref runtime.Data.BuildingIdentity;
        ref var profile = ref runtime.Data.BuildingProfile;
        id.BuildingKind = ShopContextSeedRules.MapShopKindToBuildingKind(id.ShopKind);
        id.BuildingIndex = geo.Place.ActiveBuildingIndex;
        id.CityType = (byte)Math.Clamp(geo.Location.LocationKind, 0, 2);
        id.LocationKey = ShopContextSeedRules.ComputeCurrentLocationKey(geo);

        var hasBuildingRec = (uint)id.BuildingIndex < (uint)geo.CityBuildings.Count;
        var buildingRec = hasBuildingRec ? geo.CityBuildings[id.BuildingIndex] : default;
        ResolveBuildingSeeds(geo, hasBuildingRec, in buildingRec, ref id);

        profile.BuildingTitle = ResolveBuildingTitle(in id);
        profile.MerchantName = ResolveMerchantName(geo, hasBuildingRec, in buildingRec, id.ShopkeeperSeed);
        profile.IsMainQuestContactHere = quests.MainQuest.IsAtMainQuestContact(
                geo.Location.ProvinceIndex,
                geo.Location.LocationName,
                id.BuildingKind,
                profile.BuildingTitle)
            || quests.Contact.CheckContactInBuilding(id.BuildingKind, profile.BuildingTitle).IsContactHere;
    }

    private static void ResolveBuildingSeeds(
        WorldGeography geo,
        bool hasBuildingRec,
        in CityBuildingInfo buildingRec,
        ref ShopBuildingIdentityState id)
    {
        var baseSeed = geo.Location.LocationSeed != 0u
            ? geo.Location.LocationSeed
            : (uint)Math.Max(1, geo.Location.LocationId + 1);

        if (hasBuildingRec && buildingRec.PlaceSeed.EncodedSquare != 0)
        {
            id.ShopSeed = buildingRec.PlaceSeed.EncodedSquare;
            id.ShopkeeperSeed = buildingRec.PlaceSeed.PlaceRecordWord != 0u
                ? buildingRec.PlaceSeed.PlaceRecordWord
                : buildingRec.PlaceSeed.EncodedSquare;
        }
        else
        {
            ShopContextSeedRules.DeriveSyntheticBuildingSeeds(
                baseSeed,
                id.BuildingIndex,
                id.BuildingKind,
                out id.ShopSeed,
                out id.ShopkeeperSeed);
        }

        if (id.ShopSeed == 0u)
            id.ShopSeed = 1u;
    }

    private string ResolveMerchantName(
        WorldGeography geo,
        bool hasBuildingRec,
        in CityBuildingInfo buildingRec,
        uint shopkeeperSeed)
    {
        var provIdx = Math.Clamp(geo.Location.ProvinceIndex, 0, 7);
        string merchantName;

        if (hasBuildingRec && buildingRec.PlaceSeed.PlaceRecordWord != 0u)
        {
            merchantName = session.TextEngine.GenerateNpcName(provIdx, isFemale: false, shopkeeperSeed);
        }
        else
        {
            var nameRng = ArenaRng.FromSeed(shopkeeperSeed);
            var npcFemale = (nameRng.Next() & 1u) != 0u;
            merchantName = session.TextEngine.GenerateNpcName(nameRng, provIdx, npcFemale);
        }

        return string.IsNullOrWhiteSpace(merchantName) ? "Keeper" : merchantName;
    }

    private void InitializeBuildingStock()
    {
        var stock = runtime.Data.Stock;
        stock.ClearAll();
        ref readonly var id = ref runtime.Data.BuildingIdentity;
        ref var profile = ref runtime.Data.BuildingProfile;

        switch (id.ShopKind)
        {
            case ArenaShopKind.EquipmentStore:
                stock.StoreStock = shops.StoreStock.GenerateStoreStock(id.ShopSeed, id.CityType);
                profile.ShopProfile = stock.StoreStock.Profile;
                break;

            case ArenaShopKind.MagesGuild:
                var guildLoc = ShopContextSeedRules.ComputeDosGuildLocationDword(session);
                stock.GuildStock = shops.GuildStock.GenerateGuildStock(guildLoc, id.CityType);
                profile.ShopProfile = stock.GuildStock.Profile;
                stock.GuildPotions = shops.GuildStock.GetPotionOptions();
                stock.GuildSpells = shops.GuildStock.GetPurchasableStandardSpells(profile.ShopProfile.ShopLevel);
                break;

            case ArenaShopKind.Tavern:
                runtime.Flags.PendingTavernProfileRoll = true;
                stock.TavernRooms = shops.Tavern.GetRoomOptions();
                stock.TavernDrinks = shops.Tavern.GetDrinkOptions(id.ShopkeeperSeed);
                break;

            case ArenaShopKind.Temple:
                profile.ShopProfile = shops.Rolls.RollShopProfile(WorldGeography.BuildingKindTemple, id.CityType, id.ShopSeed);
                break;

            case ArenaShopKind.Palace:
                profile.ShopProfile = shops.Rolls.RollShopProfile(WorldGeography.BuildingKindPalace, id.CityType, id.ShopSeed);
                break;
        }
    }

    private void ResolveEntryGreetings()
    {
        ref var nav = ref runtime.Data.Nav;
        ref readonly var id = ref runtime.Data.BuildingIdentity;
        ref readonly var profile = ref runtime.Data.BuildingProfile;

        if (id.ShopKind == ArenaShopKind.Palace && session.Geography.Location.ProvinceIndex == 8)
        {
            var gate = session.Quests.EvaluateEmperorPalaceGate();
            nav.StatusMessage = gate switch
            {
                EmperorPalaceGateOutcome.BeginAudience =>
                    "You bear all eight pieces of the Staff of Chaos. The Emperor will grant you an immediate audience!",
                EmperorPalaceGateOutcome.PostVictory =>
                    "Hail, Eternal Champion! The Imperial Throne honors your triumph over Jagar Tharn.",
                _ => ShopUi.Messages.EmperorBusy,
            };
            return;
        }

        nav.StatusMessage = id.ShopKind switch
        {
            ArenaShopKind.EquipmentStore => string.Empty,
            ArenaShopKind.MagesGuild => string.Empty,
            ArenaShopKind.Tavern => string.Empty,
            ArenaShopKind.Temple => string.Empty,
            ArenaShopKind.Palace => $"You stand before the royal court of {session.Geography.Location.LocationName}.",
            _ => $"Welcome to {profile.BuildingTitle}.",
        };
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
        var offerOpts = ShopUi.QuestOfferOptions;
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

    private string ResolveBuildingTitle(in ShopBuildingIdentityState id)
    {
        var geo = session.Geography;

        if (id.ShopKind == ArenaShopKind.EquipmentStore)
        {
            var expanded = session.TextEngine.ExpandMacros("%en ");

            if (!string.IsNullOrWhiteSpace(expanded))
                return expanded;
        }
        else if (id.ShopKind == ArenaShopKind.MagesGuild)
        {
            return ShopUi.Messages.MagesGuildName;
        }
        else if (id.ShopKind == ArenaShopKind.Tavern)
        {
            var expanded = session.TextEngine.ExpandMacros("%nt ");

            if (!string.IsNullOrWhiteSpace(expanded))
                return expanded;
        }

        if ((uint)id.BuildingIndex < (uint)geo.CityBuildings.Count)
        {
            var rec = geo.CityBuildings[id.BuildingIndex];

            if (!string.IsNullOrWhiteSpace(rec.GeneratedName))
                return rec.GeneratedName;
        }

        return id.ShopKind switch
        {
            ArenaShopKind.EquipmentStore => session.TextEngine.GenerateStoreName((int)id.ShopSeed),
            ArenaShopKind.MagesGuild => "Mages Guild",
            ArenaShopKind.Tavern => session.TextEngine.GenerateTavernName(
                (int)id.ShopSeed,
                geo.Location.LocationKind == WorldGeography.LocationKindCity),
            ArenaShopKind.Temple => session.TextEngine.GenerateTempleName((int)id.ShopSeed),
            ArenaShopKind.Palace => geo.Location.ProvinceIndex == 8
                ? "Imperial Palace"
                : $"Palace of {geo.Location.LocationName}",
            _ => "Service",
        };
    }
}
