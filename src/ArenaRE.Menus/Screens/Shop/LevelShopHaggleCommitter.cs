namespace ArenaRE;

/// <summary>Commits accepted haggle transactions and handles cancelled informant negotiations.</summary>
[Level]
public class LevelShopHaggleCommitter(
    AppArenaContent content,
    AppAudio audio,
    WorldSession session,
    WorldShopServices shops,
    WorldHaggle haggle,
    WorldShopQuestBundle quests,
    WorldShopTextContexts textContexts,
    LevelShopRuntime runtime)
{
    /// <summary>Finalizes an aborted or refused artifact informant negotiation when applicable.</summary>
    public void FinalizeCancelledInformantIfNeeded(uint price)
    {
        ref readonly var modal = ref runtime.Data.HaggleModal;

        if (modal.Purpose != ShopHagglePurpose.TavernInformant)
            return;

        quests.Informant.CompleteInformantHaggle(
            false,
            (ushort)Math.Min(price, ushort.MaxValue),
            session.ActiveCityData,
            modal.InformantDungeonName,
            out var updatedCityData);

        if (updatedCityData != null)
            session.SetActiveCityData(updatedCityData);
    }

    /// <summary>Executes the underlying purchase, sale, repair, identify, room rental, or informant payment.</summary>
    public void CommitHaggleAccepted(HaggleStepResult step)
    {
        var price = step.Pricing.FinalPrice;
        runtime.Data.Nav.ActiveOverlay = ShopOverlayKind.None;

        switch (runtime.Data.HaggleModal.Purpose)
        {
            case ShopHagglePurpose.StoreBuyWeapon:
            case ShopHagglePurpose.StoreBuyArmor:
            case ShopHagglePurpose.StoreSell:
            case ShopHagglePurpose.StoreRepair:
                CommitStoreTransaction(in step, price);
                break;

            case ShopHagglePurpose.GuildBuyPotion:
            case ShopHagglePurpose.GuildBuySpell:
            case ShopHagglePurpose.GuildBuyMagicItem:
            case ShopHagglePurpose.GuildIdentify:
                CommitGuildTransaction(price);
                break;

            case ShopHagglePurpose.TavernRoom:
                CommitTavernRoom(price);
                break;

            case ShopHagglePurpose.TavernInformant:
                CommitTavernInformant(price);
                break;
        }
    }

    private void CommitStoreTransaction(in HaggleStepResult step, uint price)
    {
        var stock = runtime.Data.Stock;
        ref readonly var modal = ref runtime.Data.HaggleModal;
        ref readonly var id = ref runtime.Data.BuildingIdentity;
        ref var nav = ref runtime.Data.Nav;

        switch (modal.Purpose)
        {
            case ShopHagglePurpose.StoreBuyWeapon when stock.StoreStock != null
                && (uint)modal.TargetIndex < (uint)stock.StoreStock.Weapons.Count:
                CommitStoreStockPurchase(stock.StoreStock.Weapons, modal.TargetIndex, price);
                break;
            case ShopHagglePurpose.StoreBuyArmor when stock.StoreStock != null
                && (uint)modal.TargetIndex < (uint)stock.StoreStock.Armor.Count:
                CommitStoreStockPurchase(stock.StoreStock.Armor, modal.TargetIndex, price);
                break;
            case ShopHagglePurpose.StoreSell:
                CommitStoreSell(modal.TargetIndex, price);
                break;
            case ShopHagglePurpose.StoreRepair:
                CommitStoreRepair(id.LocationKey, id.BuildingIndex, modal.TargetIndex, price, step.Pricing.RepairDays);
                break;
        }
    }

    private void CommitStoreStockPurchase(List<StoreStockEntry> list, int index, uint price)
    {
        var entry = list[index];
        ref var nav = ref runtime.Data.Nav;

        if (shops.Store.TryBuyStoreItem(entry, price, out var tx))
        {
            if (entry.IsMagic)
                list.RemoveAt(index);

            nav.StatusMessage = string.Empty;
            nav.ActiveMenuPage = ShopMenuPage.Root;
        }
        else nav.StatusMessage = tx.Reason;
    }

    private void CommitStoreSell(int slotIndex, uint price)
    {
        var soldItem = session.Player.Pack.Inventory[slotIndex];
        ref var nav = ref runtime.Data.Nav;

        if (shops.Store.TrySellItem(slotIndex, price, out var tx))
        {
            RestockSoldMagicItem(soldItem);
            audio.PlaySfx("CLICKS.VOC", 0.85f, 0f);
            nav.StatusMessage = $"Sold {ItemNamingRules.GetDisplayName(soldItem, content.Catalog.Tables)} for {price} gold.";
        }
        else nav.StatusMessage = tx.Reason;
    }

    private void CommitStoreRepair(uint locationKey, int buildingIndex, int slotIndex, uint price, int repairDays)
    {
        var item = session.Player.Pack.Inventory[slotIndex];
        var days = (ushort)Math.Clamp(repairDays, 1, ushort.MaxValue);
        ref var nav = ref runtime.Data.Nav;

        if (shops.Store.TrySubmitRepairJob(locationKey, buildingIndex, slotIndex, price, days, out var rep))
        {
            audio.PlaySfx("CLICKS.VOC", 0.85f, 0f);
            var itemName = ItemNamingRules.GetDisplayName(item, content.Catalog.Tables);
            nav.StatusMessage = $"Left {itemName} for repair ({price}g, ready in {days} day(s)).";
            nav.ActiveMenuPage = ShopMenuPage.Root;
        }
        else nav.StatusMessage = rep.Reason;
    }

    private void RestockSoldMagicItem(InventoryItem soldItem)
    {
        var storeStock = runtime.Data.Stock.StoreStock;

        if (storeStock == null)
            return;

        if (soldItem.Enchant.Payload == 0 && soldItem.Enchant.Material <= 0)
            return;

        soldItem.IsEquipped = false;
        var asking = shops.Pricing.ApplyHolidayPrice(soldItem.Value, WorldGeography.BuildingKindEquipmentStore, 2);

        if (soldItem.DosCategory == InventoryItem.DosCategoryWeapon)
        {
            storeStock.Weapons.Add(new(soldItem, asking, soldItem.Value, true, true, 0));
            storeStock.Weapons.Sort(static (a, b) => a.BaseTemplatePrice.CompareTo(b.BaseTemplatePrice));
        }
        else if (soldItem.DosCategory == InventoryItem.DosCategoryArmor)
        {
            storeStock.Armor.Add(new(soldItem, asking, soldItem.Value, false, true, soldItem.ArmorKind));
            storeStock.Armor.Sort(static (a, b) => a.BaseTemplatePrice.CompareTo(b.BaseTemplatePrice));
        }
    }

    private void CommitGuildTransaction(uint price)
    {
        var stock = runtime.Data.Stock;
        ref readonly var modal = ref runtime.Data.HaggleModal;

        switch (modal.Purpose)
        {
            case ShopHagglePurpose.GuildBuyPotion when (uint)modal.TargetIndex < (uint)stock.GuildPotions.Count:
                CommitGuildPotionPurchase(stock.GuildPotions[modal.TargetIndex], modal.Quantity, price);
                break;
            case ShopHagglePurpose.GuildBuySpell when (uint)modal.TargetIndex < (uint)stock.GuildSpells.Count:
                CommitGuildSpellPurchase(stock, stock.GuildSpells[modal.TargetIndex], price);
                break;
            case ShopHagglePurpose.GuildBuyMagicItem when stock.GuildStock != null
                && (uint)modal.TargetIndex < (uint)stock.GuildStock.Items.Count:
                CommitGuildMagicItemPurchase(stock.GuildStock, modal.TargetIndex, price);
                break;
            case ShopHagglePurpose.GuildIdentify:
                CommitGuildIdentify(modal.TargetIndex);
                break;
        }
    }

    private void CommitGuildPotionPurchase(GuildPotionOption pot, int quantity, uint price)
    {
        ref var nav = ref runtime.Data.Nav;

        if (shops.Guild.TryBuyPotions(pot.PotionKind, quantity, price, out var tx))
        {
            audio.PlaySfx("CLICKS.VOC", 0.85f, 0f);
            nav.StatusMessage = $"Purchased {quantity}x {pot.Name} for {price} gold.";
        }
        else nav.StatusMessage = tx.Reason;
    }

    private void CommitGuildSpellPurchase(ShopStockState stock, GuildSpellOption sp, uint price)
    {
        ref var nav = ref runtime.Data.Nav;

        if (shops.Guild.TryBuyStandardSpell(sp.SpellId, price, out var tx))
        {
            audio.PlaySfx("FANFARE1.VOC", 0.85f, 0f);
            nav.StatusMessage = $"Learned {sp.Spell.Name} for {price} gold!";
            stock.GuildSpells = shops.GuildStock.GetPurchasableStandardSpells(runtime.Data.BuildingProfile.ShopProfile.ShopLevel);
        }
        else nav.StatusMessage = tx.Reason;
    }

    private void CommitGuildMagicItemPurchase(GuildStockCatalog guildStock, int index, uint price)
    {
        var entry = guildStock.Items[index];
        ref var nav = ref runtime.Data.Nav;

        if (shops.Guild.TryBuyGuildMagicItem(guildStock, index, price, out var tx))
        {
            audio.PlaySfx("FANFARE1.VOC", 0.85f, 0f);
            var itemName = ItemNamingRules.GetDisplayName(entry.Item, content.Catalog.Tables);
            nav.StatusMessage = $"Purchased {itemName} for {price} gold.";
        }
        else nav.StatusMessage = tx.Reason;
    }

    private void CommitGuildIdentify(int slotIndex)
    {
        ref var nav = ref runtime.Data.Nav;

        if (shops.Guild.TryIdentifyItem(slotIndex, out var idRes))
        {
            audio.PlaySfx("FANFARE1.VOC", 0.85f, 0f);
            var revealedSlot = idRes.MergedIntoSlot >= 0 ? idRes.MergedIntoSlot : slotIndex;
            var revealedName = ItemNamingRules.GetDisplayName(
                session.Player.Pack.Inventory[revealedSlot],
                content.Catalog.Tables);
            nav.StatusMessage = idRes.FeePaid == 0u
                ? $"Identified freely as {revealedName}!"
                : $"Identified as {revealedName} for {idRes.FeePaid} gold.";
        }
        else nav.StatusMessage = idRes.Reason;
    }

    private void CommitTavernRoom(uint price)
    {
        var stock = runtime.Data.Stock;
        ref readonly var modal = ref runtime.Data.HaggleModal;

        if ((uint)modal.TargetIndex >= (uint)stock.TavernRooms.Count)
            return;

        var room = stock.TavernRooms[modal.TargetIndex];
        var days = (byte)Math.Clamp(modal.Quantity, 1, 255);
        ref readonly var id = ref runtime.Data.BuildingIdentity;
        ref var nav = ref runtime.Data.Nav;

        if (shops.Tavern.TryRentRoom(id.LocationKey, id.BuildingIndex, room.RoomTier, days, price, out var rent))
        {
            nav.StatusMessage = string.Empty;
            nav.ActiveMenuPage = ShopMenuPage.Root;
        }
        else nav.StatusMessage = rent.Reason;
    }

    private void CommitTavernInformant(uint price)
    {
        ref var nav = ref runtime.Data.Nav;

        if (session.Player.Status.Gold < price)
        {
            nav.StatusMessage = haggle.NoGoldMessageText;
            FinalizeCancelledInformantIfNeeded(price);
            return;
        }

        session.Player.Status.Gold -= price;
        ref readonly var modal = ref runtime.Data.HaggleModal;
        ref readonly var id = ref runtime.Data.BuildingIdentity;
        ref readonly var profile = ref runtime.Data.BuildingProfile;
        var infDone = quests.Informant.CompleteInformantHaggle(
            true,
            (ushort)Math.Min(price, ushort.MaxValue),
            session.ActiveCityData,
            modal.InformantDungeonName,
            out var updatedCityData);

        if (updatedCityData != null)
            session.SetActiveCityData(updatedCityData);

        if (infDone.LogTextId.HasValue)
        {
            var ctx = textContexts.BuildArtifactContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName);
            textContexts.AppendExpandedLogbookEntry(infDone.LogTextId.Value, ctx);
        }

        audio.PlaySfx("FANFARE1.VOC", 0.9f, 0f);
        nav.StatusMessage = $"The informant marks the hidden Map Dungeon on your map for {price} gold! Check your logbook.";
    }
}
