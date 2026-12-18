namespace ArenaRE;

/// <summary>Pure inventory weight, armor rating, armor class, and canonical Z-order sorting rules.</summary>
public static class PlayerArmorRules
{
    private const byte SpecialArmorBonusType85 = 0x85;
    private const byte SpecialArmorAccFirst = 0x8A;
    private const byte SpecialArmorAccLast = 0x8C;

    private static readonly int[] CanonicalBodyArmorOrder = [2, 6, 0, 3, 4, 1, 5];

    private static readonly byte[] ShieldCoverageMasks =
    [
        0b0000_0011, // 7: Buckler (0, 1)
        0b0000_1011, // 8: Round Shield (0, 1, 3)
        0b0000_1111, // 9: Kite Shield (0, 1, 2, 3)
        0b0010_1111, // 10: Tower Shield (0, 1, 2, 3, 5)
    ];

    /// <summary>Computes walk-speed encumbrance byte from carried inventory weight against Strength limits.</summary>
    public static EncumbranceCheckResult ComputeEncumbrance(
        ReadOnlySpan<InventoryItem> inventory,
        byte strength256,
        byte currentEncumbranceByte,
        ushort extraItemWeightWord)
    {
        var effectiveWord = extraItemWeightWord is 0x0080 or 0x0040 ? (ushort)0 : extraItemWeightWord;
        var itemWeight = (ushort)((effectiveWord >> 8) | (effectiveWord << 8));
        var carried = (ushort)ComputeCarriedWeightKg(inventory);

        var strPct = (ushort)Math.Max(0, ArenaRng.Scale256ToPercentSigned(strength256));
        var limit150 = (ushort)(strPct + (strPct >> 1));
        var limit200 = (ushort)(limit150 + (strPct >> 1));
        var newTotal = (ushort)(carried + itemWeight);

        if (newTotal <= limit150)
            return new(false, 0, carried, newTotal, limit150, limit200);

        if (newTotal > limit200)
            return new(true, currentEncumbranceByte, carried, newTotal, limit150, limit200);

        var denom = (ushort)(limit150 >> 1);

        if (denom == 0)
            return new(true, currentEncumbranceByte, carried, newTotal, limit150, limit200);

        var excess = (ushort)(newTotal - limit150);
        var pctQ = (ushort)((ushort)(excess << 8) / denom);
        var enc = (byte)(ArenaRng.ScalePercentTo256Signed((short)pctQ) & 0xFF);
        return new(false, enc, carried, newTotal, limit150, limit200);
    }

    /// <summary>Computes total carried inventory weight in integer kilograms.</summary>
    public static int ComputeCarriedWeightKg(ReadOnlySpan<InventoryItem> inventory)
    {
        ushort total = 0;

        for (var i = 0; i < inventory.Length; i++)
        {
            var item = inventory[i];

            if (!item.IsOccupied)
                continue;

            if (item.DosCategory is InventoryItem.DosCategoryStack or InventoryItem.DosCategoryAccessory)
                continue;

            var rawWeight = item.Metrics.WeightOrStack;

            if (rawWeight >= 0x0100)
                total = (ushort)(total + (ushort)((rawWeight >> 8) | (rawWeight << 8)));
        }

        return total;
    }

    /// <summary>Computes armor rating at <paramref name="hitLocation"/> (0..6).</summary>
    public static int GetArmorRatingAt(ReadOnlySpan<InventoryItem> inventory, int hitLocation)
    {
        if ((uint)hitLocation >= WorldPlayer.HitLocationCount)
            return 0;

        var pieceRating = 0;

        for (var i = 0; i < inventory.Length; i++)
        {
            var item = inventory[i];

            if (item.IsOccupied
                && item.IsEquipped
                && item.DosCategory == InventoryItem.DosCategoryArmor
                && item.ResolveBaseType() == hitLocation)
            {
                pieceRating = item.ArmorRating;
                break;
            }
        }

        return pieceRating + GetCoveringShieldRating(inventory, hitLocation) + GetAccessoryAndSpecialArmorRating(inventory);
    }

    /// <summary>Computes Arena Armor Class at <paramref name="hitLocation"/> (0..6).</summary>
    public static int ComputeArmorClassAt(ReadOnlySpan<InventoryItem> inventory, PlayerDerivedStats derived, int hitLocation)
    {
        var armorAt = GetArmorRatingAt(inventory, hitLocation);
        var agiPct = ArenaRng.Scale256ToPercentSigned(derived.Combat.AgilityMod);
        return 10 - ((agiPct + armorAt) / 5);
    }

    /// <summary>Computes average armor rating across all 7 hit locations plus agility defense modifier.</summary>
    public static int GetTotalArmorRating(ReadOnlySpan<InventoryItem> inventory, PlayerDerivedStats derived)
    {
        var sum = 0;

        for (var loc = 0; loc < WorldPlayer.HitLocationCount; loc++)
            sum += GetArmorRatingAt(inventory, loc);

        return (sum / WorldPlayer.HitLocationCount) + (derived.Combat.DefenceMod / 16);
    }

    /// <summary>Sorts all occupied inventory slots into canonical paperdoll Z-order.</summary>
    public static void SortInventory(Span<InventoryItem> inventory)
    {
        Span<InventoryItem> sorted = new InventoryItem[inventory.Length];
        Span<bool> taken = stackalloc bool[inventory.Length];
        var outIdx = 0;

        for (var k = 0; k < CanonicalBodyArmorOrder.Length; k++)
            AppendMatching(inventory, sorted, taken, ref outIdx, CanonicalBodyArmorOrder[k], InventoryItem.DosCategoryArmor);

        for (var shieldType = 7; shieldType <= 10; shieldType++)
            AppendMatching(inventory, sorted, taken, ref outIdx, shieldType, InventoryItem.DosCategoryArmor);

        for (var weaponType = 0; weaponType < 18; weaponType++)
            AppendMatching(inventory, sorted, taken, ref outIdx, weaponType, InventoryItem.DosCategoryWeapon);

        for (var accType = 0; accType < 4; accType++)
            AppendMatchingAccessories(inventory, sorted, taken, ref outIdx, accType, false);

        for (var accType = 0; accType < 4; accType++)
            AppendMatchingAccessories(inventory, sorted, taken, ref outIdx, accType, true);

        for (var stackType = 0; stackType < 15; stackType++)
            AppendMatching(inventory, sorted, taken, ref outIdx, stackType, InventoryItem.DosCategoryStack);

        for (var i = 0; i < inventory.Length && outIdx < sorted.Length; i++)
        {
            if (!taken[i] && inventory[i].IsOccupied)
                sorted[outIdx++] = inventory[i];
        }

        sorted.CopyTo(inventory);
    }

    private static int GetCoveringShieldRating(ReadOnlySpan<InventoryItem> inventory, int hitLocation)
    {
        var locMask = (byte)(1 << hitLocation);

        for (var shieldType = 7; shieldType <= 10; shieldType++)
        {
            for (var i = 0; i < inventory.Length; i++)
            {
                var item = inventory[i];

                if (!item.IsOccupied || !item.IsEquipped || item.DosCategory != InventoryItem.DosCategoryArmor)
                    continue;

                if (item.ResolveBaseType() != shieldType)
                    continue;

                return (ShieldCoverageMasks[shieldType - 7] & locMask) != 0 ? item.ArmorRating : 0;
            }
        }

        return 0;
    }

    private static int GetAccessoryAndSpecialArmorRating(ReadOnlySpan<InventoryItem> inventory)
    {
        var total = 0;

        for (var accType = 0; accType < 4; accType++)
        {
            for (var i = 0; i < inventory.Length; i++)
            {
                var item = inventory[i];

                if (!item.IsOccupied
                    || !item.IsEquipped
                    || item.DosCategory != InventoryItem.DosCategoryAccessory
                    || item.AccessoryKind != InventoryItem.AccessoryKindArmor
                    || item.ResolveBaseType() != accType)
                {
                    continue;
                }

                if (!item.IsArtifact)
                    total += item.ArmorRating;

                break;
            }
        }

        if (HasEquippedRawType(inventory, SpecialArmorBonusType85, out _))
            total += 15;

        for (byte specialType = SpecialArmorAccFirst; specialType <= SpecialArmorAccLast; specialType++)
        {
            if (HasEquippedRawType(inventory, specialType, out var specialItem))
                total += specialItem.ArmorRating;
        }

        return total;
    }

    private static bool HasEquippedRawType(ReadOnlySpan<InventoryItem> inventory, byte rawType, out InventoryItem found)
    {
        for (var i = 0; i < inventory.Length; i++)
        {
            var item = inventory[i];

            if (item.IsOccupied && item.IsEquipped && item.RawType == rawType)
            {
                found = item;
                return true;
            }
        }

        found = default;
        return false;
    }

    private static void AppendMatching(
        ReadOnlySpan<InventoryItem> src,
        Span<InventoryItem> dst,
        Span<bool> taken,
        ref int outIdx,
        int baseType,
        byte dosCategory)
    {
        for (var i = 0; i < src.Length && outIdx < dst.Length; i++)
        {
            if (taken[i] || !src[i].IsOccupied)
                continue;

            if (src[i].DosCategory == dosCategory && src[i].ResolveBaseType() == baseType)
            {
                taken[i] = true;
                dst[outIdx++] = src[i];
            }
        }
    }

    private static void AppendMatchingAccessories(
        ReadOnlySpan<InventoryItem> src,
        Span<InventoryItem> dst,
        Span<bool> taken,
        ref int outIdx,
        int baseType,
        bool nonzeroKind)
    {
        for (var i = 0; i < src.Length && outIdx < dst.Length; i++)
        {
            if (taken[i] || !src[i].IsOccupied)
                continue;

            if (src[i].DosCategory == InventoryItem.DosCategoryAccessory
                && src[i].ResolveBaseType() == baseType
                && (src[i].AccessoryKind != 0) == nonzeroKind)
            {
                taken[i] = true;
                dst[outIdx++] = src[i];
            }
        }
    }
}
