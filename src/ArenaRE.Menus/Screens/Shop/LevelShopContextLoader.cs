namespace ArenaRE;

/// <summary>Initializes deterministic building seeds, merchant names, stock catalogs, greetings, and quest turn-ins on shop load.</summary>
[Level]
public class LevelShopContextLoader(
    AppArenaContent content,
    AppAudio audio,
    WorldSession session,
    WorldShopServices shops,
    WorldShopQuestBundle quests,
    WorldShopTextContexts textContexts,
    LevelShopRuntime runtime)
{
    private ShopUiCatalog ShopUi => content.Catalog.Tables.Domains.UiScreens.ShopUi;

    /// <summary>Populates building context, generates building stock, and resolves entry greetings or quest turn-ins.</summary>
    public void InitializeForVisit()
    {
        InitializeBuildingContext();
        InitializeBuildingStock();
        ResolveEntryGreetingsAndTurnIns();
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

        var first = results[0];
        audio.PlaySfx("FANFARE1.VOC", 0.9f, 0f);
        var ctx = textContexts.BuildShopContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName, null);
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
                profile.ShopProfile = shops.Rolls.RollShopProfile(WorldGeography.BuildingKindTavern, id.CityType);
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

    private void ResolveEntryGreetingsAndTurnIns()
    {
        ref var nav = ref runtime.Data.Nav;

        if (TryHandleQuestTurnIn(out var turnInMessage))
        {
            nav.StatusMessage = turnInMessage;
            return;
        }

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
            ArenaShopKind.Temple => $"Peace be with you inside {profile.BuildingTitle}. How may the priests serve you?",
            ArenaShopKind.Palace => $"You stand before the royal court of {session.Geography.Location.LocationName}.",
            _ => $"Welcome to {profile.BuildingTitle}.",
        };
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
