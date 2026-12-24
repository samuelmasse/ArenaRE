namespace ArenaRE;

/// <summary>Equipment Store buying, selling, stealing, and repair queue services.</summary>
[World]
public class WorldStoreServices(
    ArenaRng rng,
    WorldClock clock,
    WorldPlayer player,
    WorldSessionState sessionState,
    WorldPlayerEquipment equipment,
    WorldShopRolls rolls)
{
    /// <summary>Returns the repair jobs stored for <paramref name="locationKey"/>, loading companion data if needed.</summary>
    public List<RepairJobRecord> GetRepairJobsAtLocation(uint locationKey)
    {
        var result = new List<RepairJobRecord>(DosSaveCodec.RepairSlotCount);

        for (var i = 0; i < player.Pack.RepairJobs.Count; i++)
        {
            if (player.Pack.RepairJobs[i].LocationKey == locationKey)
                result.Add(player.Pack.RepairJobs[i]);
        }

        if (result.Count == 0
            && sessionState.Archive.WorkingFiles.TryGetValue($"RE{locationKey}", out var raw)
            && raw.Length >= DosSaveCodec.RepairSlotCount * DosSaveCodec.RepairSlotBytes)
        {
            var decoded = DosCompanionCodec.ReadRepairJobs(raw);

            for (var s = 0; s < decoded.Length; s++)
            {
                if (!decoded[s].IsOccupied)
                    continue;

                var item = WorldInventoryItemCodec.FromDosBytes(decoded[s].RawItem19);
                var rec = new RepairJobRecord(locationKey, -1, item, decoded[s].ReadyTimeMinutes, 0u);
                player.Pack.RepairJobs.Add(rec);
                result.Add(rec);
            }
        }

        return result;
    }

    /// <summary>Submits an inventory item into the Equipment Store's 5-slot repair queue.</summary>
    public bool TrySubmitRepairJob(
        uint locationKey,
        int buildingIndex,
        int inventorySlot,
        uint costGold,
        ushort days,
        out RepairSubmitResult result)
    {
        if ((uint)inventorySlot >= WorldPlayer.InventorySlotCount || !player.Pack.Inventory[inventorySlot].IsOccupied)
        {
            result = new(false, "Invalid inventory slot.", default, -1);
            return false;
        }

        var existing = GetRepairJobsAtLocation(locationKey);

        if (existing.Count >= DosSaveCodec.RepairSlotCount)
        {
            result = new(false, "Repair queue is full (5 jobs maximum).", default, -1);
            return false;
        }

        var item = player.Pack.Inventory[inventorySlot];

        if (ShopRules.IsItemAtFullCondition(item))
        {
            result = new(false, "Item does not need repair.", default, -1);
            return false;
        }

        if (player.Status.Gold < costGold)
        {
            result = new(false, "Not enough gold for repair.", default, -1);
            return false;
        }

        player.Status.Gold -= costGold;
        ushort combatFlags = 0;
        equipment.RemovePlayerItem(inventorySlot, ref combatFlags);
        item.IsEquipped = false;

        var durationLo16 = (ushort)(days * WorldClock.MinutesPerDay);
        var readyAt = clock.TotalMinutes + durationLo16;
        var job = new RepairJobRecord(locationKey, buildingIndex, item, readyAt, costGold);
        player.Pack.RepairJobs.Add(job);
        SyncRepairWorkingFile(locationKey);

        result = new(true, string.Empty, job, existing.Count);
        return true;
    }

    /// <summary>Claims all completed repair jobs at <paramref name="locationKey"/>.</summary>
    public RepairClaimResult TryClaimCompletedRepairs(uint locationKey) => ClaimRepairsCore(locationKey, -1);

    /// <summary>Claims a specific completed repair job slot at <paramref name="locationKey"/>.</summary>
    public RepairClaimResult TryClaimCompletedRepairs(uint locationKey, int specificSlotIndex) =>
        ClaimRepairsCore(locationKey, specificSlotIndex);

    /// <summary>Completes purchasing an item from an Equipment Store at <paramref name="agreedPrice"/>.</summary>
    public bool TryBuyStoreItem(StoreStockEntry entry, uint agreedPrice, out ShopTransactionResult result)
    {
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

        if (equipment.CheckCarryWeight(entry.Item.Metrics.WeightOrStack, out var newEnc))
        {
            result = new(false, "Item is too heavy to carry.", 0, -1);
            return false;
        }

        player.Status.Gold -= agreedPrice;
        var item = entry.Item;
        item.IsEquipped = false;
        player.Pack.Inventory[freeSlot] = item;
        player.Status.EncumbranceByte = newEnc;
        ItemQueryRules.SortInventory(player.Pack.Inventory);

        result = new(true, string.Empty, -(long)agreedPrice, freeSlot);
        return true;
    }

    /// <summary>Completes selling an item from <paramref name="inventorySlot"/> at <paramref name="agreedPrice"/>.</summary>
    public bool TrySellItem(int inventorySlot, uint agreedPrice, out ShopTransactionResult result)
    {
        if ((uint)inventorySlot >= WorldPlayer.InventorySlotCount || !player.Pack.Inventory[inventorySlot].IsOccupied)
        {
            result = new(false, "Invalid inventory slot.", 0, -1);
            return false;
        }

        ushort combatFlags = 0;
        equipment.RemovePlayerItem(inventorySlot, ref combatFlags);
        equipment.CheckCarryWeight(0, out var newEnc);
        player.Status.EncumbranceByte = newEnc;
        player.Status.Gold += agreedPrice;

        result = new(true, string.Empty, agreedPrice, inventorySlot);
        return true;
    }

    /// <summary>Attempts to steal a random weapon or armor piece using classic rules.</summary>
    public bool TryStealStoreItem(StoreStockCatalog stock, out StealResult result) =>
        TryStealStoreItem(stock, false, out result);

    /// <summary>Attempts to steal a random weapon or armor piece from an Equipment Store.</summary>
    public bool TryStealStoreItem(StoreStockCatalog stock, bool fixRemoveStolen, out StealResult result) =>
        TryStealStoreItemCore(stock, fixRemoveStolen, deferWitnessRoll: false, out result);

    /// <summary>
    /// Attempts to steal a random weapon or armor piece without rolling the post-message witness check on failure.
    /// </summary>
    public bool TryStealStoreItemDeferredWitness(StoreStockCatalog stock, bool fixRemoveStolen, out StealResult result) =>
        TryStealStoreItemCore(stock, fixRemoveStolen, deferWitnessRoll: true, out result);

    private bool TryStealStoreItemCore(
        StoreStockCatalog stock, bool fixRemoveStolen, bool deferWitnessRoll, out StealResult result)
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

        var pickWeapon = rng.Range(0, 2) != 0;
        var list = pickWeapon ? stock.Weapons : stock.Armor;

        if (list.Count == 0)
            list = pickWeapon ? stock.Armor : stock.Weapons;

        if (list.Count == 0)
        {
            result = new(false, lockpick, null, -1, "Store has no stock available to steal.");
            return false;
        }

        var pickIdx = rng.Range(0, list.Count);
        var stolen = list[pickIdx].Item;
        stolen.IsEquipped = false;
        var freeSlot = ItemQueryRules.FindFreeSlot(player.Pack.Inventory);

        if (freeSlot < 0)
        {
            result = new(false, lockpick, null, -1, "Inventory is full.");
            return false;
        }

        if (equipment.CheckCarryWeight(stolen.Metrics.WeightOrStack, out var newEnc))
        {
            result = new(false, lockpick, null, -1, "Stolen item is too heavy to carry.");
            return false;
        }

        player.Pack.Inventory[freeSlot] = stolen;
        player.Status.EncumbranceByte = newEnc;
        ItemQueryRules.SortInventory(player.Pack.Inventory);

        if (fixRemoveStolen)
            list.RemoveAt(pickIdx);

        result = new(true, lockpick, stolen, freeSlot, string.Empty);
        return true;
    }

    private RepairClaimResult ClaimRepairsCore(uint locationKey, int specificSlotIndex)
    {
        var now = clock.TotalMinutes;
        var claimed = new List<InventoryItem>();
        var pendingCount = 0;
        var failedCount = 0;
        var soonestRemaining = uint.MaxValue;
        var locationIndex = 0;

        for (var i = 0; i < player.Pack.RepairJobs.Count;)
        {
            var job = player.Pack.RepairJobs[i];

            if (job.LocationKey != locationKey)
            {
                i++;
                continue;
            }

            var currentLocalIdx = locationIndex++;

            if ((specificSlotIndex >= 0 && currentLocalIdx != specificSlotIndex) || job.ReadyAtMinute > now)
            {
                if (job.ReadyAtMinute > now)
                {
                    pendingCount++;
                    soonestRemaining = Math.Min(soonestRemaining, job.ReadyAtMinute - now);
                }

                i++;
                continue;
            }

            if (!TryCollectSingleRepair(job, out var repaired))
            {
                failedCount++;
                i++;
                continue;
            }

            player.Pack.RepairJobs.RemoveAt(i);
            claimed.Add(repaired);
        }

        if (claimed.Count > 0)
            SyncRepairWorkingFile(locationKey);

        return new(claimed.Count, pendingCount, failedCount, pendingCount > 0 ? soonestRemaining : 0u, claimed);
    }

    private bool TryCollectSingleRepair(RepairJobRecord job, out InventoryItem repaired)
    {
        repaired = default;
        var freeSlot = ItemQueryRules.FindFreeSlot(player.Pack.Inventory);

        if (freeSlot < 0 || equipment.CheckCarryWeight(job.Item.Metrics.WeightOrStack, out var newEncumbrance))
            return false;

        repaired = job.Item;
        repaired.IsEquipped = false;

        if (repaired.DosCategory == InventoryItem.DosCategoryAccessory
            && repaired.AccessoryKind == InventoryItem.AccessoryKindSpell)
            repaired.Metrics.HandsOrCharges = (byte)repaired.Durability.Condition;
        else repaired.Durability.Condition = repaired.Durability.MaxCondition;

        player.Pack.Inventory[freeSlot] = repaired;
        player.Status.EncumbranceByte = newEncumbrance;
        ItemQueryRules.SortInventory(player.Pack.Inventory);
        return true;
    }

    private void SyncRepairWorkingFile(uint locationKey)
    {
        var slots = new DosRepairSlotRecord[DosSaveCodec.RepairSlotCount];
        var written = 0;

        for (var i = 0; i < player.Pack.RepairJobs.Count && written < DosSaveCodec.RepairSlotCount; i++)
        {
            var job = player.Pack.RepairJobs[i];

            if (job.LocationKey != locationKey)
                continue;

            var rawItem = new byte[InventoryItem.DosRecordBytes];
            WorldInventoryItemCodec.WriteDosBytes(job.Item, rawItem);
            slots[written++] = new(true, job.ReadyAtMinute, rawItem);
        }

        for (var s = written; s < DosSaveCodec.RepairSlotCount; s++)
            slots[s] = new(false, 0u, new byte[InventoryItem.DosRecordBytes]);

        sessionState.Archive.WorkingFiles[$"RE{locationKey}"] = DosCompanionCodec.WriteRepairJobs(slots);
    }
}
