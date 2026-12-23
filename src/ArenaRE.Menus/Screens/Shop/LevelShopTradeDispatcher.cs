namespace ArenaRE;

/// <summary>Routes Equipment Store, Repair, and Mages Guild menu, list, numeric, confirmation, and spell-preview actions.</summary>
[Level]
public class LevelShopTradeDispatcher(
    LevelShopRuntime runtime,
    LevelShopStoreController store,
    LevelShopRepairController repair,
    LevelShopGuildController guild,
    LevelShopSpellPreviewController spellPreview,
    LevelShopSpellmakerController spellmaker)
{
    /// <summary>Polls the active Mages Guild standard spell preview screen.</summary>
    public void UpdateSpellPreviewOverlay() => spellPreview.UpdateSpellPreviewOverlay();

    /// <summary>Buys the currently previewed guild spell for Modern UI.</summary>
    public void ModernSpellPreviewBuy() => spellPreview.ModernBuyPreviewedSpell();

    /// <summary>Returns from the guild spell preview back to the spell list for Modern UI.</summary>
    public void ModernSpellPreviewBack() => spellPreview.ModernBackToList();

    /// <summary>Executes an Equipment Store menu label, routing Repair to <see cref="LevelShopRepairController"/>.</summary>
    public void ExecuteStoreMenuAction(string label)
    {
        if (label == "Repair")
        {
            repair.OpenRepairFlow();
            return;
        }

        store.ExecuteMenuAction(label);
    }

    /// <summary>Executes a Mages Guild menu label, including Spellmaker entry.</summary>
    public void ExecuteGuildMenuAction(string label)
    {
        if (label is "Spellmaker" or "Make Spells")
        {
            if (guild.CanEnterSpellmaker())
                spellmaker.EnterSpellmaker();

            return;
        }

        guild.ExecuteMenuAction(label);
    }

    /// <summary>Routes a Store or Guild list row selection; returns true if handled.</summary>
    public bool TryExecuteListSelection(ShopListPurpose purpose, int index)
    {
        var invMap = runtime.Data.Stock.InventorySlotMap;

        switch (purpose)
        {
            case ShopListPurpose.StoreBuyWeapons:
                store.SelectBuyWeapon(index);
                return true;

            case ShopListPurpose.StoreBuyArmor:
                store.SelectBuyArmor(index);
                return true;

            case ShopListPurpose.StoreSellInventory when (uint)index < (uint)invMap.Count:
                store.BeginSellSlot(invMap[index], confirmedEquipped: false);
                return true;

            case ShopListPurpose.StoreRepairInventory when (uint)index < (uint)invMap.Count:
                repair.BeginRepairSlot(invMap[index]);
                return true;

            case ShopListPurpose.StoreRepairJobs:
                repair.SelectClaimRepairJob(index);
                return true;

            case ShopListPurpose.StoreRepairReasons:
                repair.SelectRepairReason(index);
                return true;

            case ShopListPurpose.GuildBuyPotions:
                guild.SelectBuyPotion(index);
                return true;

            case ShopListPurpose.GuildBuySpells:
                spellPreview.OpenSpellPreview(index);
                return true;

            case ShopListPurpose.GuildBuyMagicItems:
                guild.SelectBuyMagicItem(index);
                return true;

            case ShopListPurpose.GuildIdentifyInventory when (uint)index < (uint)invMap.Count:
                guild.BeginIdentifySlot(invMap[index]);
                return true;

            default:
                return false;
        }
    }

    /// <summary>Routes Store/Guild numeric prompts; returns true if handled.</summary>
    public bool TryCommitNumericInput(ShopNumericPromptPurpose purpose, int targetIndex, uint parsed)
    {
        switch (purpose)
        {
            case ShopNumericPromptPurpose.GuildPotionQuantity:
                guild.CommitPotionQuantity(targetIndex, parsed);
                return true;

            case ShopNumericPromptPurpose.RepairGoldOffer:
                repair.CommitRepairGoldOffer(parsed);
                return true;

            case ShopNumericPromptPurpose.RepairDaysOffer:
                repair.CommitRepairDaysOffer(parsed);
                return true;

            default:
                return false;
        }
    }

    /// <summary>Routes Store/Guild Yes/No confirmations; returns true if handled.</summary>
    public bool TryCommitYesNoChoice(ShopYesNoPurpose purpose, int payloadIndex, int choice)
    {
        switch (purpose)
        {
            case ShopYesNoPurpose.ConfirmSellEquipped:
                if (choice == 0)
                    store.BeginSellSlot(payloadIndex, confirmedEquipped: true);
                else runtime.Data.Nav.StatusMessage = "Kept your equipped item.";

                return true;

            case ShopYesNoPurpose.RepairNewOrOld:
                repair.CommitRepairNewOrOldChoice(choice);
                return true;

            case ShopYesNoPurpose.ConfirmRepairQuote:
                repair.CommitRepairQuoteChoice(payloadIndex, choice);
                return true;

            case ShopYesNoPurpose.ConfirmGuildIdentify:
                guild.CommitGuildIdentifyChoice(payloadIndex, choice);
                return true;

            default:
                return false;
        }
    }
}
