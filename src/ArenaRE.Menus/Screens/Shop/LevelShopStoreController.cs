namespace ArenaRE;

/// <summary>Handles Equipment Store menus, item buying/selling, and shoplifting.</summary>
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

    /// <summary>Executes a chosen Equipment Store stacked menu option (other than Repair).</summary>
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
            case "Steal":
                ExecuteStoreSteal();
                break;
        }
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
        ref readonly var profile = ref runtime.Data.BuildingProfile;
        var displayName = ItemNamingRules.GetDisplayName(item, tables);

        if (item.RawType >= 0x80 || (item.DosCategory != InventoryItem.DosCategoryStack && item.Durability.Condition == 0))
        {
            runtime.Data.Nav.StatusMessage = $"{profile.MerchantName} has no interest in buying {displayName}.";
            return;
        }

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

        StartSellHaggle(invSlot, in item, displayName);
    }

    private void StartSellHaggle(int invSlot, in InventoryItem item, string displayName)
    {
        ref readonly var id = ref runtime.Data.BuildingIdentity;
        ref readonly var profile = ref runtime.Data.BuildingProfile;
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

    private void OpenStoreStockList(bool hasItems, ShopListPurpose purpose, string emptyMessage)
    {
        if (!hasItems)
        {
            runtime.Data.Nav.StatusMessage = emptyMessage;
            return;
        }

        runtime.OpenList(purpose);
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

        shops.Store.TryStealStoreItemDeferredWitness(storeStock, false, out var steal);

        if (steal.Lockpick.Succeeded)
        {
            var itemName = steal.StolenItem is { } si
                ? ItemNamingRules.GetDisplayName(si, content.Catalog.Tables)
                : string.Empty;
            var stolenMsg = ShopUi.Messages.StolenItemFormat.Replace("%s", itemName, StringComparison.Ordinal);
            transitions.DissolveMessageBoxIn(stolenMsg, 0x60, false);
            return;
        }

        transitions.DissolveMessageBoxIn(
            ShopUi.Messages.StealFailedMessage,
            0x60,
            false,
            HandleFailedStoreStealWitness,
            useFontA: true);
    }

    private void HandleFailedStoreStealWitness()
    {
        if (shops.Rolls.RollShopWitnessCheck(ShopContextSeedRules.ClassicStealMessageBoxWitnessBias, true))
            crimeHandler.TriggerCrimeGuardsAndClose(string.Empty);
    }
}
