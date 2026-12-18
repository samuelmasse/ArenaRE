namespace ArenaRE;

/// <summary>Handles Equipment Store menus, item buying/selling, repairs, and shoplifting.</summary>
[Level]
public class LevelShopStoreController(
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
                nav.ActiveMenuPage = ShopMenuPage.StoreRepair;
                nav.StatusMessage = "Leave damaged equipment for repair or collect finished pieces.";
                break;
            case "Repair an Item":
                OpenStoreRepairList();
                break;
            case var claim when claim.StartsWith("Claim Repairs", StringComparison.Ordinal):
                ExecuteClaimRepairs();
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

        if (!confirmedEquipped && item.IsEquipped && item.DosCategory != InventoryItem.DosCategoryStack)
        {
            runtime.BeginYesNo(
                ShopYesNoPurpose.ConfirmSellEquipped,
                invSlot,
                "SELL EQUIPPED ITEM",
                ShopUi.Messages.EquippedSellConfirm,
                "Yes",
                "No",
                null);
            return;
        }

        var sellValue = ShopContextSeedRules.ComputeItemSellValue(in item);
        var displayName = ItemNamingRules.GetDisplayName(item, tables);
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

    /// <summary>Begins a repair price and duration negotiation for the selected inventory slot.</summary>
    public void BeginRepairSlot(int invSlot)
    {
        var item = session.Player.Pack.Inventory[invSlot];
        var tables = content.Catalog.Tables;
        ref var nav = ref runtime.Data.Nav;

        if (ShopRules.IsItemAtFullCondition(item))
        {
            nav.StatusMessage = $"{ItemNamingRules.GetDisplayName(item, tables)} is already in fine condition and needs no repair.";
            return;
        }

        if (item.DosCategory == InventoryItem.DosCategoryStack)
        {
            nav.StatusMessage = $"{ItemNamingRules.GetDisplayName(item, tables)} cannot be repaired.";
            return;
        }

        runtime.Data.HaggleFlow.RepairDaysMode = false;
        ref readonly var id = ref runtime.Data.BuildingIdentity;
        ref readonly var profile = ref runtime.Data.BuildingProfile;
        var displayName = ItemNamingRules.GetDisplayName(item, tables);
        var ctx = textContexts.BuildShopContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName, displayName);
        var personality = session.Player.Attributes.Attrs256[(int)PlayerAttribute.Personality];
        haggleController.BeginHaggle(
            ShopHagglePurpose.StoreRepair,
            invSlot,
            1,
            new(
                HaggleMode.Repair,
                item.Value,
                new(
                    profile.ShopProfile.ShopQuality,
                    profile.ShopProfile.PriceFactor,
                    personality,
                    4,
                    WorldGeography.BuildingKindEquipmentStore),
                new(profile.MerchantName, displayName, 0, null, 0, ctx),
                false,
                false),
            $"Repair {displayName}");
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

    private void OpenStoreRepairList()
    {
        var existing = shops.Store.GetRepairJobsAtLocation(runtime.Data.BuildingIdentity.LocationKey);

        if (existing.Count >= DosSaveCodec.RepairSlotCount)
        {
            runtime.Data.Nav.StatusMessage = "My workbench is full (5 items maximum). Come back after claiming a repair.";
            return;
        }

        OpenStoreInventoryList(ShopListPurpose.StoreRepairInventory, "You have no items in your pack to repair.");
    }

    private void ExecuteStoreSteal()
    {
        var storeStock = runtime.Data.Stock.StoreStock;

        if (storeStock == null)
            return;

        if (shops.Store.TryStealStoreItem(storeStock, out var steal))
        {
            audio.PlaySfx("CLICKS.VOC", 0.85f, 0f);
            var itemName = steal.StolenItem is { } si
                ? ItemNamingRules.GetDisplayName(si, content.Catalog.Tables)
                : "an item";
            runtime.Data.Nav.StatusMessage = $"You deftly pocket {itemName} without being noticed!";
            return;
        }

        if (steal.Lockpick.GuardsAlerted)
        {
            crimeHandler.TriggerCrimeGuardsAndClose("Stop thief! Guards! Guards!");
            return;
        }

        runtime.Data.Nav.StatusMessage = string.IsNullOrWhiteSpace(steal.Reason)
            ? "You fail to lift anything from the counter, though nobody noticed."
            : steal.Reason;
    }

    private void ExecuteClaimRepairs()
    {
        var claim = shops.Store.TryClaimCompletedRepairs(runtime.Data.BuildingIdentity.LocationKey);
        ref var nav = ref runtime.Data.Nav;

        if (claim.ClaimedCount > 0)
        {
            audio.PlaySfx("FANFARE1.VOC", 0.85f, 0f);
            var tables = content.Catalog.Tables;
            var names = string.Join(", ", claim.ClaimedItems.Select(it => ItemNamingRules.GetDisplayName(it, tables)));
            var remainText = ShopContextSeedRules.FormatRemainingDuration(claim.SoonestRemainingMinutes);
            nav.StatusMessage = claim.PendingCount > 0
                ? $"Claimed {names}. {claim.PendingCount} item(s) still being worked on ({remainText})."
                : $"Claimed repaired gear: {names}.";
            nav.ActiveMenuPage = ShopMenuPage.Root;
            return;
        }

        if (claim.FailedTooHeavyOrFull > 0)
        {
            nav.StatusMessage = "Your repaired item is ready, but your pack is full or too heavy to carry it.";
            return;
        }

        if (claim.PendingCount > 0)
        {
            var remainText = ShopContextSeedRules.FormatRemainingDuration(claim.SoonestRemainingMinutes);
            nav.StatusMessage = $"Your repairs are not ready yet. Earliest completion in {remainText}.";
            return;
        }

        nav.StatusMessage = "You have no items currently left here for repair.";
    }
}
