namespace ArenaRE;

/// <summary>Pure inventory slot search, class equip validation, accessory clash detection, removal, and Z-order sorting rules.</summary>
public static class ItemQueryRules
{
    /// <summary>Checks whether <paramref name="classDef"/> can equip <paramref name="item"/> using classic rules.</summary>
    public static bool CanClassEquip(in InventoryItem item, ClassDef classDef, out string reason) =>
        CanClassEquip(item, classDef, false, out reason);

    /// <summary>Checks whether <paramref name="classDef"/> can equip <paramref name="item"/>.</summary>
    public static bool CanClassEquip(in InventoryItem item, ClassDef classDef, bool fixKnightShield, out string reason)
    {
        if (!item.IsOccupied)
        {
            reason = "Empty inventory slot.";
            return false;
        }

        if (item.RawType >= InventoryItem.SpecialTypeGoldCharm)
        {
            reason = "This item cannot be equipped.";
            return false;
        }

        if (item.Durability.Condition == 0)
        {
            reason = "This item is broken and cannot be equipped.";
            return false;
        }

        if (item.DosCategory == InventoryItem.DosCategoryStack)
        {
            reason = "Potions cannot be equipped.";
            return false;
        }

        var baseType = item.ResolveBaseType();

        if (item.DosCategory == InventoryItem.DosCategoryWeapon)
            return CheckWeaponEquip(classDef, baseType, out reason);

        if (item.DosCategory == InventoryItem.DosCategoryArmor)
            return CheckArmorEquip(item, classDef, baseType, fixKnightShield, out reason);

        reason = string.Empty;
        return true;
    }

    /// <summary>Returns whether equipping an unequipped enchanted accessory clashes with an already worn accessory.</summary>
    public static bool HasAccessoryClash(in InventoryItem item, ReadOnlySpan<InventoryItem> inventory)
    {
        if (item.IsArtifact || item.IsEquipped || !item.IsEnchanted || item.DosCategory != InventoryItem.DosCategoryAccessory)
            return false;

        var candidateKind = item.AccessoryKind;
        var wantedType = (int)item.RawType;
        var occupied = CountOccupiedSlots(inventory);
        var start = 0;
        var rem = occupied;

        while (rem > 0)
        {
            var slotIdx = FindEquippedSlot(inventory, start, rem, wantedType, InventoryItem.DosCategoryAccessory);

            if (slotIdx < 0)
                return false;

            var worn = inventory[slotIdx];
            var wornKind = worn.AccessoryKind;

            if (wornKind == candidateKind || (wornKind != 0 && candidateKind != 0))
                return !IsExemptSpecialAccessory(worn, candidateKind, wantedType);

            var nextStart = slotIdx + 1;
            var consumed = nextStart - start;

            if (consumed >= rem)
                return false;

            rem -= consumed;
            start = nextStart;
        }

        return false;
    }

    /// <summary>Finds the first occupied identified stack matching <paramref name="baseType"/>.</summary>
    public static int FindMatchingUnmarkedStack(ReadOnlySpan<InventoryItem> slots, int baseType)
    {
        for (var i = 0; i < slots.Length; i++)
        {
            var slot = slots[i];

            if (slot.IsOccupied
                && slot.DosCategory == InventoryItem.DosCategoryStack
                && !slot.IsUnidentified
                && slot.ResolveBaseType() == baseType)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Finds the first unoccupied inventory slot index, or -1 if full.</summary>
    public static int FindFreeSlot(ReadOnlySpan<InventoryItem> slots)
    {
        for (var i = 0; i < slots.Length; i++)
        {
            if (!slots[i].IsOccupied)
                return i;
        }

        return -1;
    }

    /// <summary>Counts occupied inventory slots in <paramref name="slots"/>.</summary>
    public static int CountOccupiedSlots(ReadOnlySpan<InventoryItem> slots)
    {
        var count = 0;

        for (var i = 0; i < slots.Length; i++)
        {
            if (slots[i].IsOccupied)
                count++;
        }

        return count;
    }

    /// <summary>Searches up to <paramref name="maxSlots"/> from <paramref name="startIndex"/> for a matching item.</summary>
    public static int FindItemSlot(
        ReadOnlySpan<InventoryItem> slots,
        int startIndex,
        int maxSlots,
        int baseType,
        byte category,
        out int remaining)
    {
        var idx = startIndex;

        for (var rem = maxSlots; rem > 0 && (uint)idx < (uint)slots.Length; rem--, idx++)
        {
            var slot = slots[idx];

            if (slot.IsOccupied && slot.ResolveBaseType() == baseType && slot.DosCategory == category)
            {
                remaining = rem - 1;
                return idx;
            }
        }

        remaining = 0;
        return -1;
    }

    /// <summary>Finds the first equipped slot matching (<paramref name="baseType"/>, <paramref name="category"/>).</summary>
    public static int FindEquippedSlot(
        ReadOnlySpan<InventoryItem> slots,
        int startIndex,
        int limit,
        int baseType,
        byte category)
    {
        var cursor = startIndex;
        var rem = limit;

        while (rem > 0 && (uint)cursor < (uint)slots.Length)
        {
            var hit = FindItemSlot(slots, cursor, rem, baseType, category, out var afterRem);

            if (hit < 0)
                return -1;

            if (slots[hit].IsEquipped)
                return hit;

            cursor = hit + 1;
            rem = afterRem;
        }

        return -1;
    }

    /// <summary>Finds the first equipped weapon slot within <paramref name="occupiedCount"/> slots.</summary>
    public static int FindWornWeapon(ReadOnlySpan<InventoryItem> slots, int occupiedCount)
    {
        var limit = Math.Min(occupiedCount, slots.Length);

        for (var i = 0; i < limit; i++)
        {
            if (slots[i].IsEquipped && slots[i].DosCategory == InventoryItem.DosCategoryWeapon)
                return i;
        }

        return -1;
    }

    /// <summary>Finds a currently worn shield or two-handed weapon within <paramref name="occupiedCount"/> slots.</summary>
    public static int FindWornShieldOrTwoHander(ReadOnlySpan<InventoryItem> slots, int occupiedCount, ItemTables items)
    {
        var limit = Math.Min(occupiedCount, slots.Length);

        for (var i = 0; i < limit; i++)
        {
            var slot = slots[i];

            if (!slot.IsEquipped)
                continue;

            var baseType = slot.ResolveBaseType(items);

            if (baseType < 0 || slot.DosCategory == InventoryItem.DosCategoryAccessory)
                continue;

            if (slot.DosCategory == InventoryItem.DosCategoryArmor && InventoryItem.IsShieldBaseType(baseType))
                return i;

            if (slot.DosCategory == InventoryItem.DosCategoryWeapon)
            {
                var hands = items.WeaponHands != null && (uint)baseType < (uint)items.WeaponHands.Length
                    ? items.WeaponHands[baseType]
                    : (byte)ArenaCatalogs.GetWeapon(baseType).Hands;

                if (hands == 2)
                    return i;
            }
        }

        return -1;
    }

    /// <summary>Removes one unit of a stack or deletes and left-compacts slot <paramref name="slotIndex"/>.</summary>
    public static void RemoveItem(Span<InventoryItem> slots, int slotIndex)
    {
        if ((uint)slotIndex >= (uint)slots.Length)
            return;

        if (slots[slotIndex].DosCategory == InventoryItem.DosCategoryStack)
        {
            slots[slotIndex].IsOccupied = true;
            var nextCount = (ushort)(slots[slotIndex].Metrics.WeightOrStack - 1);
            slots[slotIndex].Metrics.WeightOrStack = nextCount;

            if ((short)nextCount >= 0)
                return;
        }

        for (var i = slotIndex; i + 1 < slots.Length; i++)
            slots[i] = slots[i + 1];

        slots[^1] = default;
    }

    /// <summary>Sorts occupied slots in <paramref name="slots"/> into canonical paperdoll Z-order using in-place swaps.</summary>
    public static void SortInventory(Span<InventoryItem> slots) => ItemSortRules.SortInventory(slots);

    private static bool CheckWeaponEquip(ClassDef classDef, int baseType, out string reason)
    {
        if (classDef.CanUseWeapon((byte)(baseType & 0xFF)))
        {
            reason = string.Empty;
            return true;
        }

        reason = $"A {classDef.Name} cannot use this weapon.";
        return false;
    }

    private static bool CheckArmorEquip(
        in InventoryItem item,
        ClassDef classDef,
        int baseType,
        bool fixKnightShield,
        out string reason)
    {
        var checkClass = classDef.Index;
        byte checkKind;

        if (InventoryItem.IsShieldBaseType(baseType))
        {
            if (!classDef.CanUseShield((byte)(baseType & 0xFF)))
            {
                reason = $"A {classDef.Name} cannot use this shield.";
                return false;
            }

            if (fixKnightShield)
                checkKind = item.ArmorKind;
            else
            {
                checkClass = classDef.Index * 2;
                checkKind = (byte)(baseType & 0xFF);
            }
        }
        else
        {
            checkKind = item.ArmorKind;

            if (checkKind < classDef.MinArmorKind)
            {
                reason = $"A {classDef.Name} cannot wear this armor.";
                return false;
            }
        }

        if (checkClass == InventoryItem.KnightClassIndex && checkKind == InventoryItem.ArmorKindLeather)
        {
            reason = $"A {classDef.Name} cannot wear leather armor.";
            return false;
        }

        reason = string.Empty;
        return true;
    }

    private static bool IsExemptSpecialAccessory(in InventoryItem equippedSlot, byte candidateKind, int candidateBaseType) =>
        candidateKind != 0
        && candidateBaseType == 3
        && (equippedSlot.RawType == InventoryItem.SpecialTypeAccA
            || equippedSlot.RawType == InventoryItem.SpecialTypeAccB);
}
