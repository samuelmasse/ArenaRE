namespace ArenaRE;

/// <summary>Handles Equipment Store menus, item buying/selling, repairs, and shoplifting.</summary>
[Level]
public class LevelShopStoreController(
    AppArenaContent content,
    WorldSession session,
    WorldShopServices shops,
    WorldShopTextContexts textContexts,
    LevelShopRuntime runtime,
    LevelShopTransitions transitions,
    LevelShopHaggleController haggleController,
    LevelShopCrimeHandler crimeHandler)
{
    private ShopUiCatalog ShopUi => content.Catalog.Tables.Domains.UiScreens.ShopUi;

    /// <summary>Executes a chosen Equipment Store stacked menu option.</summary>
    public void ExecuteMenuAction(string label)
    {
        var stock = runtime.Data.Stock;
        ref var nav = ref runtime.Data.Nav;

        switch (label)
        {
            case "Buy":
                nav.ActiveMenuPage = ShopMenuPage.StoreBuy;
                nav.StatusMessage = string.Empty;
                break;
            case "Weapon":
            case "Weapons":
                OpenStoreStockList(
                    stock.StoreStock != null && stock.StoreStock.Weapons.Count > 0,
                    ShopListPurpose.StoreBuyWeapons,
                    "I have no weapons suited for your class right now.");
                break;
            case "Armor":
                OpenStoreStockList(
                    stock.StoreStock != null && stock.StoreStock.Armor.Count > 0,
                    ShopListPurpose.StoreBuyArmor,
                    "I have no armor suited for your class right now.");
                break;
            case "Sell":
                OpenStoreInventoryList(ShopListPurpose.StoreSellInventory, "You have nothing in your pack to sell.");
                break;
            case "Repair":
                OpenRepairFlow();
                break;
            case "Steal":
                ExecuteStoreSteal();
                break;
        }
    }

    private void OpenStoreStockList(bool hasItems, ShopListPurpose purpose, string emptyMessage)
    {
        if (!hasItems)
        {
            runtime.Data.Nav.StatusMessage = emptyMessage;
            return;
        }

        runtime.OpenList(purpose);
    }

    /// <summary>Starts a buy negotiation for the selected weapon stock entry.</summary>
    public void SelectBuyWeapon(int index)
    {
        var storeStock = runtime.Data.Stock.StoreStock;

        if (storeStock == null || (uint)index >= (uint)storeStock.Weapons.Count)
            return;

        BeginStoreBuyEntry(ShopHagglePurpose.StoreBuyWeapon, index, storeStock.Weapons[index]);
    }

    /// <summary>Starts a buy negotiation for the selected armor stock entry.</summary>
    public void SelectBuyArmor(int index)
    {
        var storeStock = runtime.Data.Stock.StoreStock;

        if (storeStock == null || (uint)index >= (uint)storeStock.Armor.Count)
            return;

        BeginStoreBuyEntry(ShopHagglePurpose.StoreBuyArmor, index, storeStock.Armor[index]);
    }

    /// <summary>Begins selling an inventory slot, prompting first if it is currently equipped.</summary>
    public void BeginSellSlot(int invSlot, bool confirmedEquipped)
    {
        var item = session.Player.Pack.Inventory[invSlot];
        var tables = content.Catalog.Tables;
        ref readonly var id = ref runtime.Data.BuildingIdentity;
        ref readonly var profile = ref runtime.Data.BuildingProfile;
        ref var nav = ref runtime.Data.Nav;

        if (item.RawType >= 0x80 || (item.DosCategory != InventoryItem.DosCategoryStack && item.Durability.Condition == 0))
        {
            nav.StatusMessage = $"{profile.MerchantName} has no interest in buying {ItemNamingRules.GetDisplayName(item, tables)}.";
            return;
        }

        var displayName = ItemNamingRules.GetDisplayName(item, tables);

        if (!confirmedEquipped && item.IsEquipped && item.DosCategory != InventoryItem.DosCategoryStack)
        {
            var confirmPrompt = ShopUi.Messages.EquippedSellConfirm.Replace("%s", displayName, StringComparison.Ordinal);
            var confirmOpts = ShopUi.QuestOfferOptions;
            runtime.BeginYesNo(
                ShopYesNoPurpose.ConfirmSellEquipped,
                invSlot,
                "SELL EQUIPPED ITEM",
                confirmPrompt,
                confirmOpts.Length > 0 ? confirmOpts[0] : "Yes",
                confirmOpts.Length > 1 ? confirmOpts[1] : "No",
                null);
            return;
        }

        var sellValue = ShopContextSeedRules.ComputeItemSellValue(in item);
        var ctx = textContexts.BuildShopContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName, displayName);
        var personality = session.Player.Attributes.Attrs256[(int)PlayerAttribute.Personality];
        haggleController.BeginHaggle(
            ShopHagglePurpose.StoreSell,
            invSlot,
            1,
            new(
                HaggleMode.Sell,
                sellValue,
                new(
                    profile.ShopProfile.ShopQuality,
                    profile.ShopProfile.PriceFactor,
                    personality,
                    0,
                    WorldGeography.BuildingKindEquipmentStore),
                new(profile.MerchantName, displayName, 1, null, 0, ctx),
                false,
                false),
            $"Sell {displayName}");
    }

    /// <summary>Begins the Equipment Store repair quote flow for the selected inventory slot.</summary>
    public void BeginRepairSlot(int invSlot)
    {
        if ((uint)invSlot >= WorldPlayer.InventorySlotCount || !session.Player.Pack.Inventory[invSlot].IsOccupied)
        {
            runtime.Data.Nav.ActiveOverlay = ShopOverlayKind.None;
            return;
        }

        var item = session.Player.Pack.Inventory[invSlot];
        var displayName = ItemNamingRules.GetDisplayName(item, content.Catalog.Tables);

        if (ShopRules.IsItemAtFullCondition(item) || item.DosCategory == InventoryItem.DosCategoryStack)
        {
            runtime.ShowStripMessage(ShopRepairTextHelper.FormatItemWhole(displayName));
            return;
        }

        var existing = shops.Store.GetRepairJobsAtLocation(runtime.Data.BuildingIdentity.LocationKey);

        if (existing.Count >= DosSaveCodec.RepairSlotCount)
        {
            runtime.ShowStripMessage(ShopRepairTextHelper.WrapStripText(ShopRepairTextHelper.HandsFullMessage));
            return;
        }

        var (costGold, days) = ShopRepairTextHelper.ComputeDefaultTerms(item.Value);
        ref var quote = ref runtime.Submodals.RepairQuote;
        quote.InventorySlot = invSlot;
        quote.ItemName = displayName;
        quote.AskedPrice = item.Value;
        quote.CostGold = costGold;
        quote.Days = days;

        ShowRepairQuoteConfirmation(
            invSlot,
            ShopRepairTextHelper.TextInitialQuote,
            "Sure I could fix that %i for you. It'll take %t days and cost %a gold. You want me to get started?");
    }

    /// <summary>Commits the player's New (0), Old (1), or Cancel (2) choice on the repair prompt.</summary>
    public void CommitRepairNewOrOldChoice(int choice)
    {
        if (choice == 0)
        {
            OpenStoreRepairList();
            return;
        }

        if (choice == 1)
        {
            var jobs = shops.Store.GetRepairJobsAtLocation(runtime.Data.BuildingIdentity.LocationKey);

            if (jobs.Count == 0)
            {
                OpenStoreRepairList();
                return;
            }

            runtime.OpenList(ShopListPurpose.StoreRepairJobs);
            return;
        }

        runtime.Data.Nav.ActiveMenuPage = ShopMenuPage.Root;
    }

    /// <summary>Commits the player's Yes (0), No (1), or Cancel (2) response to an active repair quote.</summary>
    public void CommitRepairQuoteChoice(int invSlot, int choice)
    {
        if (choice == 0)
        {
            PayAndSubmitRepairJob(invSlot);
            return;
        }

        if (choice == 1)
        {
            runtime.OpenList(ShopListPurpose.StoreRepairReasons);
            return;
        }

        runtime.Data.Nav.ActiveMenuPage = ShopMenuPage.Root;
    }

    /// <summary>Handles selection of one of the three refusal reasons after turning down a repair quote.</summary>
    public void SelectRepairReason(int index)
    {
        if (index == 0)
        {
            var prompt = LoadRawTemplate(
                ShopRepairTextHelper.TextAskGold,
                "I can cut the cost, but it'll take longer. How much gold do you want to spend?");
            runtime.BeginNumericInput(
                ShopNumericPromptPurpose.RepairGoldOffer,
                runtime.Submodals.RepairQuote.InventorySlot,
                "REPAIR OFFER",
                ShopRepairTextHelper.WrapStripText(prompt),
                null,
                string.Empty,
                4,
                true);
            return;
        }

        if (index == 1)
        {
            var prompt = LoadRawTemplate(
                ShopRepairTextHelper.TextAskDays,
                "I can cut down the time but it'll cost more. How many days can you wait?");
            runtime.BeginNumericInput(
                ShopNumericPromptPurpose.RepairDaysOffer,
                runtime.Submodals.RepairQuote.InventorySlot,
                "REPAIR DAYS",
                ShopRepairTextHelper.WrapStripText(prompt),
                null,
                string.Empty,
                4,
                true);
            return;
        }

        var declined = LoadRawTemplate(ShopRepairTextHelper.TextDeclined, "Well, if you change your mind, I'll be here.");
        runtime.Data.Nav.ActiveMenuPage = ShopMenuPage.Root;
        runtime.ShowStripMessage(ShopRepairTextHelper.WrapStripText(declined));
    }

    /// <summary>Computes a counter-quote from the player's custom repair gold offer.</summary>
    public void CommitRepairGoldOffer(uint parsed)
    {
        var offer = (ushort)(parsed & 0xFFFFu);

        if (offer == 0)
        {
            runtime.Data.Nav.ActiveMenuPage = ShopMenuPage.Root;
            return;
        }

        ref var quote = ref runtime.Submodals.RepairQuote;
        quote.CostGold = offer;
        quote.Days = ShopRepairTextHelper.ComputeDerivedTerm(quote.AskedPrice, offer);
        ShowRepairQuoteConfirmation(
            quote.InventorySlot,
            ShopRepairTextHelper.TextGoldQuote,
            "Fine, I'll charge you %a gp but it'll take %t days to get done. Is that okay?");
    }

    /// <summary>Computes a counter-quote from the player's requested repair turnaround days.</summary>
    public void CommitRepairDaysOffer(uint parsed)
    {
        var desiredDays = (ushort)(parsed & 0xFFFFu);

        if (desiredDays == 0)
        {
            runtime.Data.Nav.ActiveMenuPage = ShopMenuPage.Root;
            return;
        }

        ref var quote = ref runtime.Submodals.RepairQuote;
        quote.Days = desiredDays;
        quote.CostGold = ShopRepairTextHelper.ComputeDerivedTerm(quote.AskedPrice, desiredDays);
        ShowRepairQuoteConfirmation(
            quote.InventorySlot,
            ShopRepairTextHelper.TextDaysQuote,
            "Fine. I can get it done in %t days, but it'll cost you %a gold. Is that okay?");
    }

    /// <summary>Inspects or claims the selected pending repair job at this Equipment Store.</summary>
    public void SelectClaimRepairJob(int index)
    {
        ref readonly var id = ref runtime.Data.BuildingIdentity;
        var jobs = shops.Store.GetRepairJobsAtLocation(id.LocationKey);

        if ((uint)index >= (uint)jobs.Count)
        {
            runtime.Data.Nav.ActiveOverlay = ShopOverlayKind.None;
            return;
        }

        var job = jobs[index];
        var itemName = ItemNamingRules.GetDisplayName(job.Item, content.Catalog.Tables);
        var now = session.Clock.TotalMinutes;
        runtime.Data.Nav.ActiveMenuPage = ShopMenuPage.Root;

        if (job.ReadyAtMinute > now)
        {
            ShowRepairNotReadyMessage(itemName, job.ReadyAtMinute - now);
            return;
        }

        var claim = shops.Store.TryClaimCompletedRepairs(id.LocationKey, index);
        var readyMsg = ShopRepairTextHelper.FormatItemReady(itemName);

        if (claim.ClaimedCount > 0)
        {
            runtime.ShowStripMessage(readyMsg, () => runtime.Flags.LingeringHaggleButtonsImg = "YESNO.IMG");
            return;
        }

        var failMsg = ItemQueryRules.FindFreeSlot(session.Player.Pack.Inventory) < 0
            ? content.Catalog.Tables.Domains.WorldDomain.Quests.Assets.InventoryFullMessage
            : "You are carrying too much weight to hold this item.";
        runtime.ShowStripMessage(readyMsg, () => runtime.ShowStripMessage(ShopRepairTextHelper.WrapStripText(failMsg)));
    }

    private void BeginStoreBuyEntry(ShopHagglePurpose purpose, int index, StoreStockEntry entry)
    {
        ref readonly var id = ref runtime.Data.BuildingIdentity;
        ref readonly var profile = ref runtime.Data.BuildingProfile;
        var itemName = ItemNamingRules.GetDisplayName(entry.Item, content.Catalog.Tables);
        var ctx = textContexts.BuildShopContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName, itemName);
        var personality = session.Player.Attributes.Attrs256[(int)PlayerAttribute.Personality];
        haggleController.BeginHaggle(
            purpose,
            index,
            1,
            new(
                HaggleMode.Buy,
                entry.AskingPrice,
                new(
                    profile.ShopProfile.ShopQuality,
                    profile.ShopProfile.PriceFactor,
                    personality,
                    0,
                    WorldGeography.BuildingKindEquipmentStore),
                new(profile.MerchantName, itemName, 1, null, 0, ctx),
                false,
                false),
            $"Buy {itemName}");
    }

    private void OpenStoreInventoryList(ShopListPurpose purpose, string emptyMessage)
    {
        runtime.Data.Stock.RefreshOccupiedInventoryMap(session);

        if (runtime.Data.Stock.InventorySlotMap.Count == 0)
        {
            runtime.Data.Nav.StatusMessage = emptyMessage;
            return;
        }

        runtime.OpenList(purpose);
    }

    private void OpenRepairFlow()
    {
        var jobs = shops.Store.GetRepairJobsAtLocation(runtime.Data.BuildingIdentity.LocationKey);

        if (jobs.Count == 0)
        {
            OpenStoreRepairList();
            return;
        }

        runtime.Flags.LingeringHaggleButtonsImg = "NEWOLD.IMG";
        runtime.BeginYesNo(
            ShopYesNoPurpose.RepairNewOrOld,
            0,
            "REPAIR SERVICE",
            ShopRepairTextHelper.WhichJobPrompt,
            "New",
            "Old",
            "Cancel");
    }

    private void OpenStoreRepairList()
    {
        var existing = shops.Store.GetRepairJobsAtLocation(runtime.Data.BuildingIdentity.LocationKey);

        if (existing.Count >= DosSaveCodec.RepairSlotCount)
        {
            runtime.ShowStripMessage(ShopRepairTextHelper.WrapStripText(ShopRepairTextHelper.HandsFullMessage));
            return;
        }

        OpenStoreInventoryList(ShopListPurpose.StoreRepairInventory, "You have no items in your pack to repair.");
    }

    private void ShowRepairQuoteConfirmation(int invSlot, int templateId, string fallback)
    {
        ref readonly var quote = ref runtime.Submodals.RepairQuote;
        var rawTemplate = LoadRawTemplate(templateId, fallback);
        var body = ShopRepairTextHelper.FormatRepairQuote(rawTemplate, quote.ItemName, quote.CostGold, quote.Days);
        runtime.Flags.LingeringHaggleButtonsImg = "YESNO.IMG";
        runtime.BeginYesNo(ShopYesNoPurpose.ConfirmRepairQuote, invSlot, "REPAIR QUOTE", body, "Yes", "No", "Cancel");
    }

    private void PayAndSubmitRepairJob(int invSlot)
    {
        ref readonly var quote = ref runtime.Submodals.RepairQuote;
        ref readonly var id = ref runtime.Data.BuildingIdentity;
        var costGold = quote.CostGold;
        var days = quote.Days;
        var locationKey = id.LocationKey;
        var buildingIndex = id.BuildingIndex;
        var acceptedRaw = LoadRawTemplate(ShopRepairTextHelper.TextAccepted, "Good, I'll get to it as soon as I can.");
        var acceptedMsg = ShopRepairTextHelper.WrapStripText(acceptedRaw);
        runtime.Flags.LingeringHaggleButtonsImg = "YESNO.IMG";
        runtime.Data.Nav.ActiveMenuPage = ShopMenuPage.Root;
        runtime.ShowStripMessage(
            acceptedMsg,
            () => FinalizeRepairPayment(locationKey, buildingIndex, invSlot, costGold, days));
    }

    private void FinalizeRepairPayment(uint locationKey, int buildingIndex, int invSlot, uint costGold, ushort days)
    {
        if (session.Player.Status.Gold < costGold)
        {
            var noGold = ShopRepairTextHelper.WrapStripText(content.Catalog.Tables.Domains.WorldDomain.Shops.NoGoldMessage);
            runtime.ShowStripMessage(noGold);
            return;
        }

        if (shops.Store.TrySubmitRepairJob(locationKey, buildingIndex, invSlot, costGold, days, out _))
        {
            ItemQueryRules.SortInventory(session.Player.Pack.Inventory);
            session.Player.ComputeEncumbranceByte();
        }
    }

    private void ShowRepairNotReadyMessage(string itemName, uint remainingMinutes)
    {
        int textId;
        ushort amount;
        string fallback;

        if (remainingMinutes >= WorldClock.MinutesPerDay)
        {
            textId = ShopRepairTextHelper.TextNotReadyDays;
            amount = (ushort)((remainingMinutes / WorldClock.MinutesPerDay) & 0xFFFFu);
            fallback = "Your %s is not ready yet. Check back with me in %u days.";
        }
        else if (remainingMinutes > 6u * WorldClock.MinutesPerHour)
        {
            textId = ShopRepairTextHelper.TextNotReadyHours;
            amount = (ushort)((remainingMinutes / WorldClock.MinutesPerHour) & 0xFFFFu);
            fallback = "Your %s is not ready yet. I am almost done with it. Check back with me in %u hours.";
        }
        else
        {
            textId = ShopRepairTextHelper.TextNotReadyAnyMinute;
            amount = (ushort)(remainingMinutes & 0xFFFFu);
            fallback = "Your %s should be ready any minute. I have one of my men working on it as we speak.";
        }

        var raw = LoadRawTemplate(textId, fallback);
        runtime.ShowDialogStripMessage(ShopRepairTextHelper.FormatNotReadyStatus(raw, itemName, amount));
    }

    private string LoadRawTemplate(int textId, string fallback)
    {
        var templates = runtime.Submodals.RawTemplates;

        if (templates == null && content.IsLoaded && content.Archive.TryReadAllBytes("TEMPLATE.DAT", out var raw))
        {
            templates = TemplateDat.Parse(raw);
            runtime.Submodals.RawTemplates = templates;
        }

        if (templates == null || !templates.TryGet(textId, out var variants) || variants.Count == 0)
            return fallback;

        var filtered = TextFormattingRules.FilterTemplateText(TextFormattingRules.SelectTemplateVariant(variants, session.Rng));
        return string.IsNullOrWhiteSpace(filtered) ? fallback : filtered;
    }

    private void ExecuteStoreSteal()
    {
        var storeStock = runtime.Data.Stock.StoreStock;

        if (storeStock == null)
            return;

        if (ItemQueryRules.FindFreeSlot(session.Player.Pack.Inventory) < 0)
        {
            var invFullMsg = content.Catalog.Tables.Domains.WorldDomain.Quests.Assets.InventoryFullMessage;
            transitions.DissolveMessageBoxIn(invFullMsg, 0x60, false);
            return;
        }

        shops.Store.TryStealStoreItem(storeStock, out var steal);

        if (steal.Lockpick.Succeeded)
        {
            var itemName = steal.StolenItem is { } si
                ? ItemNamingRules.GetDisplayName(si, content.Catalog.Tables)
                : string.Empty;
            var stolenMsg = ShopUi.Messages.StolenItemFormat.Replace("%s", itemName, StringComparison.Ordinal);
            transitions.DissolveMessageBoxIn(stolenMsg, 0x60, false);
            return;
        }

        Action? failDismiss = steal.Lockpick.GuardsAlerted
            ? () => crimeHandler.TriggerCrimeGuardsAndClose(string.Empty)
            : null;
        transitions.DissolveMessageBoxIn(ShopUi.Messages.StealFailedMessage, 0x60, false, failDismiss);
    }
}
