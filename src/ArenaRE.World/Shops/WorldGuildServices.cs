namespace ArenaRE;

/// <summary>Mages Guild purchasing, Detect Magic identification, and stealing services.</summary>
[World]
public class WorldGuildServices(
    ArenaRng rng,
    WorldPlayer player,
    WorldSessionState sessionState,
    WorldShopPricing pricing,
    WorldShopRolls rolls)
{
    /// <summary>Purchases <paramref name="quantity"/> potions of <paramref name="potionKind"/> at the agreed price.</summary>
    public bool TryBuyPotions(byte potionKind, int quantity, uint agreedTotalPrice, out ShopTransactionResult result)
    {
        var qty = Math.Clamp(quantity, 1, 255);

        if (potionKind >= ShopRules.PotionTypeCount)
        {
            result = new(false, "Invalid potion type.", 0, -1);
            return false;
        }

        if (player.Status.Gold < agreedTotalPrice)
        {
            result = new(false, "Not enough gold.", 0, -1);
            return false;
        }

        var existingSlot = ItemQueryRules.FindMatchingUnmarkedStack(player.Pack.Inventory, potionKind);

        if (existingSlot >= 0)
        {
            var stack = player.Pack.Inventory[existingSlot];
            stack.StackCount = Math.Min(stack.StackCount + qty, InventoryItem.MaxStackCountWord + 1);
            player.Pack.Inventory[existingSlot] = stack;
            player.Status.Gold -= agreedTotalPrice;
            result = new(true, string.Empty, -(long)agreedTotalPrice, existingSlot);
            return true;
        }

        var freeSlot = ItemQueryRules.FindFreeSlot(player.Pack.Inventory);

        if (freeSlot < 0)
        {
            result = new(false, "Inventory is full.", 0, -1);
            return false;
        }

        player.Status.Gold -= agreedTotalPrice;
        player.Pack.Inventory[freeSlot] = ItemFactory.CreatePotion(potionKind, qty, false);
        ItemQueryRules.SortInventory(player.Pack.Inventory);
        result = new(true, string.Empty, -(long)agreedTotalPrice, freeSlot);
        return true;
    }

    /// <summary>Purchases standard spell <paramref name="spellId"/> for <paramref name="agreedPrice"/>, rejecting duplicates.</summary>
    public bool TryBuyStandardSpell(int spellId, uint agreedPrice, out ShopTransactionResult result) =>
        TryBuyStandardSpell(spellId, agreedPrice, true, out result);

    /// <summary>Purchases standard spell <paramref name="spellId"/> for <paramref name="agreedPrice"/>.</summary>
    public bool TryBuyStandardSpell(
        int spellId,
        uint agreedPrice,
        bool rejectDuplicate,
        out ShopTransactionResult result)
    {
        if (!ShopRules.CanAccessSpellServices(player.Identity.ClassByte))
        {
            result = new(false, "Only spellcasting classes may purchase spells.", 0, -1);
            return false;
        }

        var spells = sessionState.Archive.StandardSpells;

        if ((uint)spellId >= (uint)spells.Count || !spells[spellId].IsDefined)
        {
            result = new(false, "Invalid spell ID.", 0, -1);
            return false;
        }

        if (rejectDuplicate && player.Pack.KnownSpellIds.Contains(spellId))
        {
            result = new(false, "Spell is already known.", 0, -1);
            return false;
        }

        if (player.Status.Gold < agreedPrice)
        {
            result = new(false, "Not enough gold.", 0, -1);
            return false;
        }

        player.Status.Gold -= agreedPrice;
        player.Pack.KnownSpellIds.Add(spellId);
        result = new(true, string.Empty, -(long)agreedPrice, -1);
        return true;
    }

    /// <summary>Completes purchasing a generated magic accessory from a Mages Guild at <paramref name="agreedPrice"/>.</summary>
    public bool TryBuyGuildMagicItem(
        GuildStockCatalog stock,
        int stockIndex,
        uint agreedPrice,
        out ShopTransactionResult result)
    {
        if ((uint)stockIndex >= (uint)stock.Items.Count)
        {
            result = new(false, "Invalid magic stock index.", 0, -1);
            return false;
        }

        if (player.Status.Gold < agreedPrice)
        {
            result = new(false, "Not enough gold.", 0, -1);
            return false;
        }

        var freeSlot = ItemQueryRules.FindFreeSlot(player.Pack.Inventory);

        if (freeSlot < 0)
        {
            result = new(false, "Inventory is full.", 0, -1);
            return false;
        }

        var item = stock.Items[stockIndex].Item;
        item.IsEquipped = false;
        player.Status.Gold -= agreedPrice;
        player.Pack.Inventory[freeSlot] = item;
        ItemQueryRules.SortInventory(player.Pack.Inventory);
        stock.Items.RemoveAt(stockIndex);

        result = new(true, string.Empty, -(long)agreedPrice, freeSlot);
        return true;
    }

    /// <summary>Computes the holiday-adjusted Mages Guild identification fee for <paramref name="itemValue"/>.</summary>
    public uint ComputeIdentifyFee(uint itemValue) => pricing.ComputeIdentifyFee(itemValue);

    /// <summary>Identifies an unidentified inventory item at the Mages Guild, merging identified potion stacks.</summary>
    public bool TryIdentifyItem(int inventorySlot, out IdentifyResult result)
    {
        if ((uint)inventorySlot >= WorldPlayer.InventorySlotCount || !player.Pack.Inventory[inventorySlot].IsOccupied)
        {
            result = new(false, false, 0u, -1, "Invalid inventory slot.");
            return false;
        }

        var item = player.Pack.Inventory[inventorySlot];

        if (!item.IsUnidentified)
        {
            result = new(false, true, 0u, -1, "Item is already identified.");
            return false;
        }

        var fee = pricing.ComputeIdentifyFee(item.Value);

        if (player.Status.Gold < fee)
        {
            result = new(false, false, 0u, -1, "Not enough gold to identify item.");
            return false;
        }

        player.Status.Gold -= fee;
        item.IsUnidentified = false;
        player.Pack.Inventory[inventorySlot] = item;
        var mergedSlot = TryMergeIdentifiedPotion(inventorySlot, item);
        result = new(true, false, fee, mergedSlot, string.Empty);
        return true;
    }

    /// <summary>Attempts to steal a potion or magic accessory from a Mages Guild.</summary>
    public bool TryStealGuildItem(GuildStockCatalog stock, out StealResult result)
    {
        var stealMagic = stock.Items.Count > 0 && rng.Range(0, 2) != 0;
        return TryStealGuildItem(stock, stealMagic, out result);
    }

    /// <summary>Attempts to steal either a potion or a magic accessory from a Mages Guild.</summary>
    public bool TryStealGuildItem(GuildStockCatalog stock, bool stealMagicItems, out StealResult result) =>
        TryStealGuildItemCore(stock, stealMagicItems, deferWitnessRoll: false, out result);

    /// <summary>
    /// Attempts to steal either a potion or a magic accessory without rolling the post-message witness check on failure.
    /// </summary>
    public bool TryStealGuildItemDeferredWitness(GuildStockCatalog stock, bool stealMagicItems, out StealResult result) =>
        TryStealGuildItemCore(stock, stealMagicItems, deferWitnessRoll: true, out result);

    private bool TryStealGuildItemCore(
        GuildStockCatalog stock, bool stealMagicItems, bool deferWitnessRoll, out StealResult result)
    {
        var lockpick = deferWitnessRoll
            ? rolls.RollShopLockpickOnly(stock.Profile.ShopLevel)
            : rolls.RollShopLockpick(stock.Profile.ShopLevel, true);

        if (!lockpick.Succeeded)
        {
            var msg = lockpick.GuardsAlerted ? "Caught stealing; town guards alerted." : "Stealing attempt failed.";
            result = new(false, lockpick, null, -1, msg);
            return false;
        }

        return stealMagicItems && stock.Items.Count > 0
            ? TryStealGuildMagicAccessory(stock, lockpick, out result)
            : TryStealGuildPotion(lockpick, out result);
    }

    private int TryMergeIdentifiedPotion(int inventorySlot, in InventoryItem item)
    {
        if (item.DosCategory != InventoryItem.DosCategoryStack)
            return -1;

        for (var i = 0; i < WorldPlayer.InventorySlotCount; i++)
        {
            if (i == inventorySlot)
                continue;

            var other = player.Pack.Inventory[i];

            if (!other.IsOccupied || other.DosCategory != InventoryItem.DosCategoryStack)
                continue;

            if (other.IsUnidentified || other.SubType != item.SubType)
                continue;

            other.StackCount = Math.Min(other.StackCount + item.StackCount, InventoryItem.MaxStackCountWord + 1);
            player.Pack.Inventory[i] = other;
            ItemQueryRules.RemoveItem(player.Pack.Inventory, inventorySlot);
            return i;
        }

        return -1;
    }

    private bool TryStealGuildPotion(ShopLockpickOutcome lockpick, out StealResult result)
    {
        var potion = rolls.RollPotion(false);
        var existing = ItemQueryRules.FindMatchingUnmarkedStack(player.Pack.Inventory, potion.SubType);

        if (existing >= 0)
        {
            var stack = player.Pack.Inventory[existing];
            stack.StackCount = Math.Min(stack.StackCount + 1, InventoryItem.MaxStackCountWord + 1);
            player.Pack.Inventory[existing] = stack;
            result = new(true, lockpick, potion, existing, string.Empty);
            return true;
        }

        var freeSlot = ItemQueryRules.FindFreeSlot(player.Pack.Inventory);

        if (freeSlot < 0)
        {
            result = new(false, lockpick, null, -1, "Inventory is full.");
            return false;
        }

        player.Pack.Inventory[freeSlot] = potion;
        ItemQueryRules.SortInventory(player.Pack.Inventory);
        result = new(true, lockpick, potion, freeSlot, string.Empty);
        return true;
    }

    private bool TryStealGuildMagicAccessory(
        GuildStockCatalog stock,
        ShopLockpickOutcome lockpick,
        out StealResult result)
    {
        var pickIdx = rng.Range(0, stock.Items.Count);
        var stolen = stock.Items[pickIdx].Item;
        stolen.IsEquipped = false;
        var freeSlot = ItemQueryRules.FindFreeSlot(player.Pack.Inventory);

        if (freeSlot < 0)
        {
            result = new(false, lockpick, stolen, -1, "Inventory is full.");
            return false;
        }

        player.Pack.Inventory[freeSlot] = stolen;
        ItemQueryRules.SortInventory(player.Pack.Inventory);
        stock.Items.RemoveAt(pickIdx);
        result = new(true, lockpick, stolen, freeSlot, string.Empty);
        return true;
    }
}
