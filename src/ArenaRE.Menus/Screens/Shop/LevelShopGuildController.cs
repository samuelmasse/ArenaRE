namespace ArenaRE;

/// <summary>Handles Mages Guild menus, potions, magic accessories, identification, and guild theft.</summary>
[Level]
public class LevelShopGuildController(
    AppArenaContent content,
    AppAudio audio,
    WorldSession session,
    WorldShopServices shops,
    WorldShopTextContexts textContexts,
    LevelShopRuntime runtime,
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
        var stock = runtime.Data.Stock;
        ref var nav = ref runtime.Data.Nav;

        switch (label)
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
                ExecuteGuildSteal();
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
        runtime.BeginNumericInput(
            ShopNumericPromptPurpose.GuildPotionQuantity,
            index,
            $"BUY {pot.Name.ToUpperInvariant()}",
            $"How many {pot.Name} potions would you like? ({pot.UnitPrice}g each)",
            "Enter quantity (1 - 99)",
            "1",
            6,
            false);
    }

    /// <summary>Starts a guild buy haggle for the entered potion batch quantity.</summary>
    public void CommitPotionQuantity(int targetIndex, uint parsed)
    {
        var potions = runtime.Data.Stock.GuildPotions;

        if ((uint)targetIndex >= (uint)potions.Count)
            return;

        var qty = (int)Math.Clamp(parsed, 1u, 99u);
        var pot = potions[targetIndex];
        var total = ShopContextSeedRules.ComputePotionBatchTotal(pot.UnitPrice, qty);
        ref readonly var id = ref runtime.Data.BuildingIdentity;
        ref readonly var profile = ref runtime.Data.BuildingProfile;
        var ctx = textContexts.BuildShopContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName, pot.Name);
        var personality = session.Player.Attributes.Attrs256[(int)PlayerAttribute.Personality];
        haggleController.BeginHaggle(
            ShopHagglePurpose.GuildBuyPotion,
            targetIndex,
            qty,
            new(
                HaggleMode.BuyGuild,
                total,
                new(HaggleRules.GuildBug11Quality, HaggleRules.GuildBug11Mood, personality, 0, WorldGeography.BuildingKindMagesGuild),
                new(profile.MerchantName, $"{qty}x {pot.Name}", 2, null, 0, ctx),
                false,
                false),
            $"Buy {qty}x {pot.Name}");
    }

    /// <summary>Starts a guild buy haggle for the selected magic accessory.</summary>
    public void SelectBuyMagicItem(int index)
    {
        var guildStock = runtime.Data.Stock.GuildStock;

        if (guildStock == null || (uint)index >= (uint)guildStock.Items.Count)
            return;

        var entry = guildStock.Items[index];
        ref readonly var id = ref runtime.Data.BuildingIdentity;
        ref readonly var profile = ref runtime.Data.BuildingProfile;
        var itemName = ItemNamingRules.GetDisplayName(entry.Item, content.Catalog.Tables);
        var ctx = textContexts.BuildShopContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName, itemName);
        var personality = session.Player.Attributes.Attrs256[(int)PlayerAttribute.Personality];
        haggleController.BeginHaggle(
            ShopHagglePurpose.GuildBuyMagicItem,
            index,
            1,
            new(
                HaggleMode.BuyGuild,
                entry.AskingPrice,
                new(guildStock.Profile.ShopQuality, guildStock.Profile.PriceFactor, personality, 0, WorldGeography.BuildingKindMagesGuild),
                new(profile.MerchantName, itemName, 2, null, 0, ctx),
                false,
                false),
            $"Buy {itemName}");
    }

    /// <summary>Starts an identification fee haggle for the chosen player inventory slot.</summary>
    public void BeginIdentifySlot(int invSlot)
    {
        var item = session.Player.Pack.Inventory[invSlot];
        var tables = content.Catalog.Tables;

        if (!item.IsUnidentified)
        {
            runtime.Data.Nav.StatusMessage = $"{ItemNamingRules.GetDisplayName(item, tables)} is already identified.";
            return;
        }

        ref readonly var id = ref runtime.Data.BuildingIdentity;
        ref readonly var profile = ref runtime.Data.BuildingProfile;
        var displayName = ItemNamingRules.GetDisplayName(item, tables);
        var ctx = textContexts.BuildShopContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName, displayName);
        var personality = session.Player.Attributes.Attrs256[(int)PlayerAttribute.Personality];
        haggleController.BeginHaggle(
            ShopHagglePurpose.GuildIdentify,
            invSlot,
            1,
            new(
                HaggleMode.Identify,
                item.Value,
                new(
                    profile.ShopProfile.ShopQuality,
                    profile.ShopProfile.PriceFactor,
                    personality,
                    3,
                    WorldGeography.BuildingKindMagesGuild),
                new(profile.MerchantName, displayName, 0, null, 0, ctx),
                false,
                false),
            $"Identify {displayName}");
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

    private void ExecuteGuildSteal()
    {
        var guildStock = runtime.Data.Stock.GuildStock;

        if (guildStock == null)
            return;

        if (shops.Guild.TryStealGuildItem(guildStock, out var steal))
        {
            audio.PlaySfx("CLICKS.VOC", 0.85f, 0f);
            var itemName = steal.StolenItem is { } si
                ? ItemNamingRules.GetDisplayName(si, content.Catalog.Tables)
                : "a magical item";
            runtime.Data.Nav.StatusMessage = $"You slip {itemName} into your pack unseen!";
            return;
        }

        if (steal.Lockpick.GuardsAlerted)
        {
            crimeHandler.TriggerCrimeGuardsAndClose("Thief in the Mages Guild! Guards! Seize them!");
            return;
        }

        runtime.Data.Nav.StatusMessage = string.IsNullOrWhiteSpace(steal.Reason)
            ? "Your sleight of hand fails, though the mages remain oblivious."
            : steal.Reason;
    }
}
