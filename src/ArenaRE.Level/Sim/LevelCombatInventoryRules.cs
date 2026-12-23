namespace ArenaRE;

/// <summary>Pure combat inventory lookup helpers for weapons, shields, armor ratings, and weapon classes.</summary>
public static class LevelCombatInventoryRules
{
    /// <summary>Tests whether shield base type <paramref name="shieldBaseType"/> (7..10) covers <paramref name="hitLocation"/>.</summary>
    public static bool IsShieldCoveringLocation(int shieldBaseType, int hitLocation, byte[][] shieldCoverageMasks)
    {
        var shieldIdx = shieldBaseType - 7;

        if ((uint)shieldIdx >= (uint)shieldCoverageMasks.Length || (uint)hitLocation >= WorldPlayer.HitLocationCount)
            return false;

        var row = shieldCoverageMasks[shieldIdx];
        return (uint)hitLocation < (uint)row.Length && (row[hitLocation] & 0x80) != 0;
    }

    /// <summary>Computes total player armor rating at <paramref name="hitLocation"/>.</summary>
    public static int ComputePlayerArmorAt(
        ReadOnlySpan<InventoryItem> inv, int hitLocation, byte[][] shieldCoverageMasks)
    {
        if ((uint)hitLocation >= WorldPlayer.HitLocationCount)
            return 0;

        var pieceSlot = FindEquippedSlot(inv, hitLocation, InventoryItem.DosCategoryArmor);
        var pieceRating = pieceSlot >= 0 ? inv[pieceSlot].ArmorRating : 0;
        var shieldSlot = FindCoveringShieldSlot(inv, hitLocation, shieldCoverageMasks);
        var shieldRating = shieldSlot >= 0 ? inv[shieldSlot].ArmorRating : 0;
        var accRating = ComputeEquippedAccessoryArmor(inv);
        return (short)(ushort)(pieceRating + shieldRating + accRating);
    }

    /// <summary>Recomputes the player's 0..9 weapon animation and damage class from equipped gear.</summary>
    public static byte ComputeWeaponClass(ReadOnlySpan<InventoryItem> inv)
    {
        var weaponSlot = FindEquippedWeaponSlot(inv);

        if (weaponSlot < 0)
        {
            var gauntletSlot = FindEquippedSlot(inv, 1, InventoryItem.DosCategoryArmor);
            var armorKind = gauntletSlot >= 0 ? (byte)Math.Clamp((int)inv[gauntletSlot].ArmorKind, 0, 2) : (byte)2;
            return (byte)(armorKind + LevelCombatRules.WeaponClassHandsMin);
        }

        var wep = inv[weaponSlot];

        if (wep.Durability.Condition == 0xFFFF)
            return 1;

        var baseType = wep.ResolveBaseType();

        if (baseType <= 0)
            return 0;

        if (baseType < 0x0B)
            return 1;

        if (baseType > 0x0F)
            return LevelCombatRules.WeaponClassBow;

        return baseType == 0x0F ? (byte)5 : (byte)((baseType - 0x0B) + 2);
    }

    /// <summary>Finds the first equipped weapon slot in <paramref name="inventory"/>, or <c>-1</c>.</summary>
    public static int FindEquippedWeaponSlot(ReadOnlySpan<InventoryItem> inventory)
    {
        for (var i = 0; i < inventory.Length; i++)
        {
            if (inventory[i].IsOccupied
                && inventory[i].IsEquipped
                && inventory[i].DosCategory == InventoryItem.DosCategoryWeapon)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Finds the first equipped item matching <paramref name="baseType"/> and <paramref name="dosCategory"/>.</summary>
    public static int FindEquippedSlot(ReadOnlySpan<InventoryItem> inventory, int baseType, byte dosCategory)
    {
        for (var i = 0; i < inventory.Length; i++)
        {
            var item = inventory[i];

            if (item.IsOccupied && item.IsEquipped
                && item.DosCategory == dosCategory
                && item.ResolveBaseType() == baseType)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Finds the first equipped item matching exact <paramref name="rawType"/>, or <c>-1</c>.</summary>
    public static int FindEquippedRawType(ReadOnlySpan<InventoryItem> inventory, byte rawType)
    {
        for (var i = 0; i < inventory.Length; i++)
        {
            var item = inventory[i];

            if (item.IsOccupied && item.IsEquipped && item.RawType == rawType)
                return i;
        }

        return -1;
    }

    /// <summary>Finds an equipped shield covering <paramref name="hitLocation"/>, or <c>-1</c>.</summary>
    public static int FindCoveringShieldSlot(
        ReadOnlySpan<InventoryItem> inventory, int hitLocation, byte[][] shieldCoverageMasks)
    {
        for (var shieldType = 7; shieldType <= 10; shieldType++)
        {
            var slot = FindEquippedSlot(inventory, shieldType, InventoryItem.DosCategoryArmor);

            if (slot < 0)
                continue;

            var baseType = inventory[slot].ResolveBaseType();
            return IsShieldCoveringLocation(baseType, hitLocation, shieldCoverageMasks) ? slot : -1;
        }

        return -1;
    }

    /// <summary>Returns the missile countdown (<c>len - idx</c>) for <paramref name="rawType"/>, or <c>null</c>.</summary>
    public static int? FindMissileCountdown(byte rawType, byte[] missileWeaponTypes)
    {
        for (var i = 0; i < missileWeaponTypes.Length; i++)
        {
            if (missileWeaponTypes[i] == rawType)
                return missileWeaponTypes.Length - i;
        }

        return null;
    }

    /// <summary>Returns the missile countdown value (<c>len - idx</c>) if a missile weapon is equipped, else <c>null</c>.</summary>
    public static int? FindEquippedMissileCountdown(ReadOnlySpan<InventoryItem> inventory, byte[] missileWeaponTypes)
    {
        var weaponSlot = FindEquippedWeaponSlot(inventory);

        if (weaponSlot < 0)
            return null;

        return FindMissileCountdown(inventory[weaponSlot].RawType, missileWeaponTypes);
    }

    private static int ComputeEquippedAccessoryArmor(ReadOnlySpan<InventoryItem> inv)
    {
        var accRating = 0;

        for (var accType = 0; accType < 4; accType++)
        {
            for (var i = 0; i < inv.Length; i++)
            {
                var item = inv[i];

                if (!item.IsOccupied
                    || !item.IsEquipped
                    || item.DosCategory != InventoryItem.DosCategoryAccessory
                    || item.AccessoryKind != InventoryItem.AccessoryKindArmor
                    || item.ResolveBaseType() != accType)
                {
                    continue;
                }

                if (!item.IsArtifact)
                    accRating += item.ArmorRating;

                break;
            }
        }

        if (FindEquippedRawType(inv, LevelCombatRules.ArtifactAurielsBow) >= 0)
            accRating += 15;

        for (var specialType = LevelCombatRules.SpecialArmorFirst;
            specialType <= LevelCombatRules.SpecialArmorLast;
            specialType++)
        {
            var slot = FindEquippedRawType(inv, specialType);

            if (slot >= 0)
                accRating += inv[slot].ArmorRating;
        }

        return accRating;
    }
}
