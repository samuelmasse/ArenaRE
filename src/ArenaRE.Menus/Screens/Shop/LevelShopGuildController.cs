namespace ArenaRE;

/// <summary>Handles Mages Guild menus, potions, magic accessories, identification, and guild theft.</summary>
[Level]
public class LevelShopGuildController(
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

    /// <summary>Validates caster class eligibility for Spellmaker, setting the refusal notice when ineligible.</summary>
    public bool CanEnterSpellmaker()
    {
        if (ShopRules.CanAccessSpellServices(session.Player.Identity.ClassByte))
            return true;

        runtime.Data.Nav.StatusMessage = ShopUi.Messages.NonCasterRefusal;
        return false;
    }

    /// <summary>Executes a chosen Mages Guild stacked menu action (other than Spellmaker entry).</summary>
    public void ExecuteMenuAction(string label)
    {
        var cleanLabel = ShopContextSeedRules.StripColorCodes(label);
        ref var nav = ref runtime.Data.Nav;

        if (nav.ActiveMenuPage == ShopMenuPage.GuildSteal)
        {
            nav.ActiveMenuPage = ShopMenuPage.Root;
            ExecuteGuildSteal(cleanLabel is "Magic items" or "Magic item");
            return;
        }

        ExecuteGuildRootAction(cleanLabel);
    }

    private void ExecuteGuildRootAction(string cleanLabel)
    {
        var stock = runtime.Data.Stock;

        switch (cleanLabel)
        {
            case "Buy":
                OpenGuildBuyMenu();
                break;
            case "Potions":
            case "Potion":
            case "Buy Potions":
                OpenGuildListIfNonEmpty(
                    stock.GuildPotions.Count > 0,
                    ShopListPurpose.GuildBuyPotions,
                    "No potions are available in this guild.");
                break;
            case "Spells":
            case "Buy Spells":
                if (!transitions.IsModernUiActive
                    && runtime.Data.Nav.ActiveMenuPage == ShopMenuPage.GuildBuy
                    && (stock.GuildStock == null || stock.GuildStock.Items.Count == 0))
                {
                    runtime.OpenList(ShopListPurpose.GuildBuyMagicItems);
                    break;
                }

                OpenGuildSpellList();
                break;
            case "Magic items":
            case "Magic item":
            case "Buy Magic Items":
                OpenGuildListIfNonEmpty(
                    stock.GuildStock != null && stock.GuildStock.Items.Count > 0,
                    ShopListPurpose.GuildBuyMagicItems,
                    "This Mages Guild currently stocks no magic accessories.");
                break;
            case "Detect Magic":
            case "Identify":
                stock.RefreshOccupiedInventoryMap(session);
                OpenGuildListIfNonEmpty(
                    stock.InventorySlotMap.Count > 0,
                    ShopListPurpose.GuildIdentifyInventory,
                    "You carry no items to identify.");
                break;
            case "Steal":
                OpenGuildStealMenuOrAttempt();
                break;
        }
    }

    private void OpenGuildListIfNonEmpty(bool hasItems, ShopListPurpose purpose, string emptyMessage)
    {
        if (!hasItems)
        {
            runtime.Data.Nav.StatusMessage = emptyMessage;
            return;
        }

        runtime.OpenList(purpose);
    }

    /// <summary>Opens the quantity numeric prompt for the selected Mages Guild potion.</summary>
    public void SelectBuyPotion(int index)
    {
        var potions = runtime.Data.Stock.GuildPotions;

        if ((uint)index >= (uint)potions.Count)
            return;

        var pot = potions[index];
        var prompt = ShopUi.Messages.GuildPotionQuantityPromptFormat.Replace("%s", pot.Name, StringComparison.Ordinal);
        runtime.BeginNumericInput(
            ShopNumericPromptPurpose.GuildPotionQuantity,
            index,
            string.Empty,
            prompt,
            null,
            string.Empty,
            2,
            true);
    }

    /// <summary>Starts a guild buy haggle for the entered potion batch quantity.</summary>
    public void CommitPotionQuantity(int targetIndex, uint parsed)
    {
        var potions = runtime.Data.Stock.GuildPotions;

        if ((uint)targetIndex >= (uint)potions.Count)
            return;

        if (parsed == 0u)
        {
            runtime.Data.Nav.StatusMessage = string.Empty;
            runtime.Data.Nav.ActiveMenuPage = ShopMenuPage.Root;
            return;
        }

        var qty = (int)(parsed & 0xFFu);
        var pot = potions[targetIndex];
        var total = ShopContextSeedRules.ComputePotionBatchTotal(pot.UnitPrice, qty);
        ref readonly var id = ref runtime.Data.BuildingIdentity;
        ref readonly var profile = ref runtime.Data.BuildingProfile;
        var ctx = textContexts.BuildShopContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName, pot.Name);
        var personality = session.Player.Attributes.Attrs256[(int)PlayerAttribute.Personality];
        runtime.Data.BuildingProfile.ShopProfile = profile.ShopProfile with
        {
            ShopQuality = HaggleRules.GuildBug11Quality,
            PriceFactor = HaggleRules.GuildBug11Mood,
        };
        haggleController.BeginHaggle(
            ShopHagglePurpose.GuildBuyPotion,
            targetIndex,
            qty,
            new(
                HaggleMode.BuyGuild,
                total,
                new(HaggleRules.GuildBug11Quality, HaggleRules.GuildBug11Mood, personality, 0, WorldGeography.BuildingKindMagesGuild),
                new(profile.MerchantName, pot.Name, 2, null, 0, ctx),
                false,
                false),
            $"Buy {qty}x {pot.Name}");
    }

    /// <summary>Starts a guild buy haggle for the selected magic accessory.</summary>
    public void SelectBuyMagicItem(int index)
    {
        var guildStock = runtime.Data.Stock.GuildStock;

        if (!transitions.IsModernUiActive
            && index == 0xFF
            && (guildStock == null || guildStock.Items.Count == 0))
        {
            BeginBuyMagicItemHaggle(index, "Mark of Wizard's fire", 0u);
            return;
        }

        if (guildStock == null || (uint)index >= (uint)guildStock.Items.Count)
            return;

        var entry = guildStock.Items[index];
        var itemName = ItemNamingRules.GetDisplayName(entry.Item, content.Catalog.Tables);
        BeginBuyMagicItemHaggle(index, itemName, entry.AskingPrice);
    }

    private void BeginBuyMagicItemHaggle(int index, string itemName, uint askingPrice)
    {
        ref readonly var id = ref runtime.Data.BuildingIdentity;
        ref readonly var profile = ref runtime.Data.BuildingProfile;
        var ctx = textContexts.BuildShopContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName, itemName);
        var personality = session.Player.Attributes.Attrs256[(int)PlayerAttribute.Personality];
        haggleController.BeginHaggle(
            ShopHagglePurpose.GuildBuyMagicItem,
            index,
            1,
            new(
                HaggleMode.BuyGuild,
                askingPrice,
                new(
                    profile.ShopProfile.ShopQuality,
                    profile.ShopProfile.PriceFactor,
                    personality,
                    0,
                    WorldGeography.BuildingKindMagesGuild),
                new(profile.MerchantName, itemName, 2, null, 0, ctx),
                false,
                false),
            $"Buy {itemName}");
    }

    /// <summary>Starts a Mages Guild identification confirmation for the chosen player inventory slot.</summary>
    public void BeginIdentifySlot(int invSlot)
    {
        var item = session.Player.Pack.Inventory[invSlot];

        if (!item.IsUnidentified)
        {
            runtime.ShowStripMessage(ShopUi.Messages.GuildAlreadyIdentified);
            return;
        }

        var fee = shops.Guild.ComputeIdentifyFee(item.Value);

        if (fee == 0u)
        {
            shops.Guild.TryIdentifyItem(invSlot, out _);
            transitions.DissolveMessageBoxIn(
                ShopUi.Messages.GuildDetectFreeMessage,
                0x60,
                false,
                () => transitions.DissolveMessageBoxIn(ShopUi.Messages.GuildIdentifiedMessage, 0x60, false));
            return;
        }

        runtime.Flags.LingeringHaggleButtonsImg = "YESNO.IMG";
        var prompt = ShopUi.Messages.GuildDetectCostFormat.Replace(
            "%lu", fee.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        runtime.BeginYesNo(
            ShopYesNoPurpose.ConfirmGuildIdentify,
            invSlot,
            string.Empty,
            prompt,
            "Yes",
            "No",
            "Cancel");
    }

    /// <summary>Commits the player's Yes/No/Cancel choice on a Mages Guild identification fee prompt.</summary>
    public void CommitGuildIdentifyChoice(int invSlot, int choice)
    {
        if (choice != 0)
        {
            runtime.Flags.LingeringHaggleButtonsImg = null;
            return;
        }

        var item = session.Player.Pack.Inventory[invSlot];
        var fee = shops.Guild.ComputeIdentifyFee(item.Value);

        if (session.Player.Status.Gold < fee)
        {
            runtime.Flags.LingeringHaggleButtonsImg = null;
            runtime.ShowStripMessage(content.Catalog.Tables.Domains.WorldDomain.Shops.NoGoldMessage);
            return;
        }

        shops.Guild.TryIdentifyItem(invSlot, out _);
        runtime.Flags.LingeringHaggleButtonsImg = "YESNO.IMG";
        transitions.DissolveMessageBoxIn(ShopUi.Messages.GuildIdentifiedMessage, 0x60, false);
    }

    private void OpenGuildBuyMenu()
    {
        var stock = runtime.Data.Stock;
        var hasStock = stock.GuildStock != null && stock.GuildStock.Items.Count >= 1;
        var canCast = ShopRules.CanAccessSpellServices(session.Player.Identity.ClassByte);
        ref var nav = ref runtime.Data.Nav;
        nav.StatusMessage = string.Empty;

        if (hasStock || canCast)
            nav.ActiveMenuPage = ShopMenuPage.GuildBuy;
        else if (stock.GuildPotions.Count > 0)
            runtime.OpenList(ShopListPurpose.GuildBuyPotions);
        else nav.StatusMessage = "No potions are available in this guild.";
    }

    private void OpenGuildSpellList()
    {
        if (!CanEnterSpellmaker())
            return;

        var stock = runtime.Data.Stock;
        stock.GuildSpells = shops.GuildStock.GetPurchasableStandardSpells(runtime.Data.BuildingProfile.ShopProfile.ShopLevel);

        if (stock.GuildSpells.Count == 0)
        {
            runtime.Data.Nav.StatusMessage = "This Mages Guild has no standard spells available for purchase.";
            return;
        }

        runtime.OpenList(ShopListPurpose.GuildBuySpells);
    }

    private void OpenGuildStealMenuOrAttempt()
    {
        var guildStock = runtime.Data.Stock.GuildStock;
        runtime.Data.Nav.StatusMessage = string.Empty;

        if (guildStock != null && guildStock.Items.Count > 0)
            runtime.Data.Nav.ActiveMenuPage = ShopMenuPage.GuildSteal;
        else ExecuteGuildSteal(false);
    }

    private void ExecuteGuildSteal(bool stealMagicItems)
    {
        var guildStock = runtime.Data.Stock.GuildStock;
        if (guildStock == null) return;

        var succeeded = shops.Guild.TryStealGuildItemDeferredWitness(guildStock, stealMagicItems, out var steal);
        if (steal.Lockpick.Succeeded)
        {
            var invFullMsg = content.Catalog.Tables.Domains.WorldDomain.Quests.Assets.InventoryFullMessage;
            if (!succeeded && !stealMagicItems) { transitions.DissolveMessageBoxIn(invFullMsg, 0x60, false); return; }
            var itemName = steal.StolenItem is { } si ? ItemNamingRules.GetDisplayName(si, content.Catalog.Tables) : string.Empty;
            var stolenMsg = ShopUi.Messages.StolenItemFormat.Replace("%s", itemName, StringComparison.Ordinal);
            Action? onDismiss = !succeeded ? () => transitions.DissolveMessageBoxIn(invFullMsg, 0x60, false) : null;
            transitions.DissolveMessageBoxIn(stolenMsg, 0x60, false, onDismiss);
            return;
        }

        transitions.DissolveMessageBoxIn(
            ShopUi.Messages.StealFailedMessage, 0x60, false, HandleFailedGuildStealWitness, useFontA: true);
    }

    private void HandleFailedGuildStealWitness()
    {
        if (shops.Rolls.RollShopWitnessCheck(ShopContextSeedRules.ClassicStealMessageBoxWitnessBias, true))
            crimeHandler.TriggerCrimeGuardsAndClose(string.Empty);
    }
}
