namespace ArenaRE;

/// <summary>Canonical paperdoll Z-order in-place sorting rules for player inventory spans.</summary>
public static class ItemSortRules
{
    private static readonly int[] CanonicalBodyArmorOrder = [2, 6, 0, 3, 4, 1, 5];

    /// <summary>Sorts occupied slots in <paramref name="slots"/> into canonical paperdoll Z-order using in-place swaps.</summary>
    public static void SortInventory(Span<InventoryItem> slots)
    {
        var count = ItemQueryRules.CountOccupiedSlots(slots);

        if (count == 0)
            return;

        Span<int> order = stackalloc int[slots.Length];
        var orderLen = BuildCanonicalOrder(slots, count, order);

        if (orderLen == 0)
            return;

        ApplyPermutationInPlace(slots, order[..orderLen]);
    }

    private static int BuildCanonicalOrder(ReadOnlySpan<InventoryItem> slots, int count, Span<int> order)
    {
        var orderLen = 0;

        for (var k = 0; k < CanonicalBodyArmorOrder.Length; k++)
            orderLen += ListMatchingItems(slots, count, CanonicalBodyArmorOrder[k], InventoryItem.DosCategoryArmor, order[orderLen..]);

        for (var shield = InventoryItem.ShieldTypeMin; shield <= InventoryItem.ShieldTypeMax; shield++)
            orderLen += ListMatchingItems(slots, count, shield, InventoryItem.DosCategoryArmor, order[orderLen..]);

        for (var weapon = 0; weapon < 18; weapon++)
            orderLen += ListMatchingItems(slots, count, weapon, InventoryItem.DosCategoryWeapon, order[orderLen..]);

        for (var acc = 0; acc < 4; acc++)
            orderLen += ListMatchingAccessories(slots, count, acc, false, order[orderLen..]);

        for (var acc = 0; acc < 4; acc++)
            orderLen += ListMatchingAccessories(slots, count, acc, true, order[orderLen..]);

        for (var stack = 0; stack < 15; stack++)
            orderLen += ListMatchingItems(slots, count, stack, InventoryItem.DosCategoryStack, order[orderLen..]);

        return orderLen;
    }

    private static void ApplyPermutationInPlace(Span<InventoryItem> slots, Span<int> order)
    {
        for (var dstIdx = 0; dstIdx < order.Length; dstIdx++)
        {
            var wantIdx = order[dstIdx];
            var replacePos = order.Length - 1;

            for (var scan = 0; scan < order.Length; scan++)
            {
                if (order[scan] == dstIdx)
                {
                    replacePos = scan;
                    break;
                }
            }

            order[replacePos] = wantIdx;
            (slots[dstIdx], slots[wantIdx]) = (slots[wantIdx], slots[dstIdx]);
            order[dstIdx] = dstIdx;
        }
    }

    private static int ListMatchingItems(
        ReadOnlySpan<InventoryItem> slots,
        int occupiedCount,
        int baseType,
        byte category,
        Span<int> dstIndices)
    {
        var rem = Math.Min(occupiedCount, slots.Length);
        var cursor = 0;
        var written = 0;

        while (rem > 0 && written < dstIndices.Length)
        {
            var hit = ItemQueryRules.FindItemSlot(slots, cursor, rem, baseType, category, out var afterRem);

            if (hit < 0)
                break;

            dstIndices[written++] = hit;
            cursor = hit + 1;
            rem = afterRem;
        }

        return written;
    }

    private static int ListMatchingAccessories(
        ReadOnlySpan<InventoryItem> slots,
        int occupiedCount,
        int baseType,
        bool nonzeroKind,
        Span<int> dstIndices)
    {
        var rem = Math.Min(occupiedCount, slots.Length);
        var cursor = 0;
        var written = 0;

        while (rem > 0 && written < dstIndices.Length)
        {
            var hit = ItemQueryRules.FindItemSlot(slots, cursor, rem, baseType, InventoryItem.DosCategoryAccessory, out var afterRem);

            if (hit < 0)
                break;

            if ((slots[hit].AccessoryKind != 0) == nonzeroKind)
                dstIndices[written++] = hit;

            cursor = hit + 1;
            rem = afterRem;
        }

        return written;
    }
}
