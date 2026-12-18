namespace ArenaRE;

/// <summary>Player 40-slot inventory, known spellbook, key ring, logbook notes, failed lockpicks, rooms, and repairs.</summary>
public class PlayerPack
{
    private readonly InventoryItem[] inventory = new InventoryItem[WorldPlayer.InventorySlotCount];
    private readonly List<int> knownSpellIds = [];
    private readonly byte[] heldKeys = new byte[WorldPlayer.KeySlotCount];
    private readonly List<string> logbookEntries = [];
    private readonly List<Vec2i> pickFailedSquares = [];
    private readonly List<RepairJobRecord> repairJobs = [];
    private readonly List<RentedRoomRecord> rentedRooms = [];

    /// <summary>Gets the 40-slot inventory span.</summary>
    public Span<InventoryItem> Inventory => inventory;
    /// <summary>Gets the list of known spell IDs (standard 0..127 and custom 128..159).</summary>
    public List<int> KnownSpellIds => knownSpellIds;
    /// <summary>Gets the 12-slot key ring (0xC5 = empty).</summary>
    public Span<byte> HeldKeys => heldKeys;
    /// <summary>Gets recorded logbook entry text lines.</summary>
    public List<string> LogbookEntries => logbookEntries;
    /// <summary>Gets recorded failed lockpick tile coordinates in the current area (max 32).</summary>
    public List<Vec2i> PickFailedSquares => pickFailedSquares;
    /// <summary>Gets active blacksmith repair jobs (max 5).</summary>
    public List<RepairJobRecord> RepairJobs => repairJobs;
    /// <summary>Gets active tavern rented room records.</summary>
    public List<RentedRoomRecord> RentedRooms => rentedRooms;

    /// <summary>Clears inventory, spells, keys, logbook lines, lockpick failures, repair jobs, and rooms.</summary>
    public void Reset()
    {
        inventory.AsSpan().Clear();
        knownSpellIds.Clear();
        heldKeys.AsSpan().Fill(0xC5);
        logbookEntries.Clear();
        pickFailedSquares.Clear();
        repairJobs.Clear();
        rentedRooms.Clear();
    }

    /// <summary>Adds <paramref name="item"/> into the first empty inventory slot, returning its index or -1 if full.</summary>
    public int AddItem(InventoryItem item)
    {
        for (var i = 0; i < inventory.Length; i++)
        {
            if (!inventory[i].IsOccupied)
            {
                inventory[i] = item;
                return i;
            }
        }

        return -1;
    }

    /// <summary>Returns the currently equipped weapon item, or default when unarmed.</summary>
    public InventoryItem GetEquippedWeapon()
    {
        for (var i = 0; i < inventory.Length; i++)
        {
            if (inventory[i].IsOccupied
                && inventory[i].DosCategory == InventoryItem.DosCategoryWeapon
                && inventory[i].IsEquipped)
            {
                return inventory[i];
            }
        }

        return default;
    }

    /// <summary>Records a failed lockpick attempt at <paramref name="tile"/> up to the cap.</summary>
    public void RecordPickFailedSquare(Vec2i tile)
    {
        if (pickFailedSquares.Contains(tile))
            return;

        if (pickFailedSquares.Count >= WorldPlayer.MaxPickFailedSquares)
            pickFailedSquares.RemoveAt(0);

        pickFailedSquares.Add(tile);
    }

    /// <summary>Returns whether the player has already failed to pick the lock at <paramref name="tile"/>.</summary>
    public bool HasPickFailedAt(Vec2i tile) => pickFailedSquares.Contains(tile);

    /// <summary>Returns whether the player currently holds key ID <paramref name="keyId"/>.</summary>
    public bool HasKey(byte keyId)
    {
        if (keyId == 0 || keyId == 0xC5)
            return false;

        for (var i = 0; i < heldKeys.Length; i++)
        {
            if (heldKeys[i] == keyId)
                return true;
        }

        return false;
    }

    /// <summary>Adds key ID <paramref name="keyId"/> to the player's key ring if not already held.</summary>
    public bool TryAddKey(byte keyId)
    {
        if (keyId == 0 || keyId == 0xC5 || HasKey(keyId))
            return false;

        for (var i = 0; i < heldKeys.Length; i++)
        {
            if (heldKeys[i] == 0xC5)
            {
                heldKeys[i] = keyId;
                return true;
            }
        }

        return false;
    }

    /// <summary>Consumes key ID <paramref name="keyId"/> from the key ring if held.</summary>
    public bool TryConsumeKey(byte keyId)
    {
        if (keyId == 0 || keyId == 0xC5)
            return false;

        for (var i = 0; i < heldKeys.Length; i++)
        {
            if (heldKeys[i] == keyId)
            {
                heldKeys[i] = 0xC5;
                return true;
            }
        }

        return false;
    }

    /// <summary>Sorts all occupied inventory slots into canonical paperdoll Z-order.</summary>
    public void SortInventory() => PlayerArmorRules.SortInventory(inventory);

    /// <summary>Computes total carried inventory weight in integer kilograms.</summary>
    public int ComputeCarriedWeightKg() => PlayerArmorRules.ComputeCarriedWeightKg(inventory);

    /// <summary>Computes armor rating at <paramref name="hitLocation"/> (0..6).</summary>
    public int GetArmorRatingAt(int hitLocation) => PlayerArmorRules.GetArmorRatingAt(inventory, hitLocation);
}
