namespace ArenaRE;

/// <summary>Routes Equipment Store and Mages Guild menu, list, numeric, confirmation, and spell-preview actions.</summary>
[Level]
public class LevelShopTradeDispatcher(
    LevelShopRuntime runtime,
    LevelShopStoreController store,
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

    /// <summary>Executes an Equipment Store menu label.</summary>
    public void ExecuteStoreMenuAction(string label) => store.ExecuteMenuAction(label);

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
                store.BeginRepairSlot(invMap[index]);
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
        if (purpose != ShopNumericPromptPurpose.GuildPotionQuantity)
            return false;

        guild.CommitPotionQuantity(targetIndex, parsed);
        return true;
    }

    /// <summary>Routes Store/Guild Yes/No confirmations; returns true if handled.</summary>
    public bool TryCommitYesNoChoice(ShopYesNoPurpose purpose, int payloadIndex, int choice)
    {
        if (purpose != ShopYesNoPurpose.ConfirmSellEquipped)
            return false;

        if (choice == 0)
            store.BeginSellSlot(payloadIndex, confirmedEquipped: true);
        else runtime.Data.Nav.StatusMessage = "Kept your equipped item.";

        return true;
    }
}
