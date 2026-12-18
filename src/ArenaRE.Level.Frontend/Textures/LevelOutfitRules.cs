namespace ArenaRE;

/// <summary>Pure humanoid armor counting, outfit look, shield variant, and weapon class resolution rules.</summary>
public static class LevelOutfitRules
{
    public const ushort OutfitNoWeapon = 0x000C;
    public const ushort OutfitMageWeapon = 0x000D;
    public const byte ClassGuardByte = 0x10;

    private const int ArmorCuirassType = 0;
    private const int ShieldTypeMin = 7;
    private const int ShieldTypeMax = 10;
    private const byte ClassSpellcasterBit = 0b0010_0000;
    private const byte ClassMonkByte = 0x4C;
    private const byte ClassBarbarianByte = 0x0F;

    /// <summary>Counts non-shield armor pieces and cuirasses per armor kind into a 7-byte scratch buffer.</summary>
    public static void OutfitCountArmor(ReadOnlySpan<InventoryItem> inventory, Span<byte> counts7)
    {
        counts7[..Math.Min(counts7.Length, 7)].Clear();

        if (counts7.Length < 7)
            return;

        for (var i = 0; i < inventory.Length; i++)
        {
            var item = inventory[i];

            if (!item.IsOccupied || item.DosCategory != InventoryItem.DosCategoryArmor)
                continue;

            var baseType = item.ResolveBaseType();
            var kind = Math.Clamp((int)item.ArmorKind, 0, 2);

            if (baseType == ArmorCuirassType)
            {
                var off = 3 + kind;
                var val = (ushort)(BinaryPrimitives.ReadUInt16LittleEndian(counts7.Slice(off, 2)) + 1);
                BinaryPrimitives.WriteUInt16LittleEndian(counts7.Slice(off, 2), val);
            }

            if (baseType is < ShieldTypeMin or > ShieldTypeMax)
            {
                var val = (ushort)(BinaryPrimitives.ReadUInt16LittleEndian(counts7.Slice(kind, 2)) + 1);
                BinaryPrimitives.WriteUInt16LittleEndian(counts7.Slice(kind, 2), val);
            }
        }
    }

    /// <summary>Selects the actor's visual armor or class look (0..6) and initial weapon index.</summary>
    public static OutfitLook ComputeOutfitLook(
        byte actorClassByte, ReadOnlySpan<InventoryItem> inventory, out ushort initialWeaponIndex)
    {
        initialWeaponIndex = OutfitNoWeapon;
        Span<byte> counts = stackalloc byte[7];
        OutfitCountArmor(inventory, counts);
        var look = OutfitLook.Unarmored;

        for (var kind = 0; kind < 3; kind++)
        {
            var pieceCount = counts[kind];
            var cuirassWord = BinaryPrimitives.ReadUInt16LittleEndian(counts.Slice(3 + kind, 2));

            if (pieceCount >= 3 && cuirassWord != 0)
            {
                look = (OutfitLook)kind;
                break;
            }
        }

        if (look >= OutfitLook.Unarmored)
        {
            if ((actorClassByte & ClassSpellcasterBit) != 0)
            {
                initialWeaponIndex = OutfitMageWeapon;
                return OutfitLook.Mage;
            }

            if (actorClassByte == ClassMonkByte)
                return OutfitLook.Monk;
        }

        return actorClassByte == ClassBarbarianByte ? OutfitLook.Barbarian : look;
    }

    /// <summary>Determines the drawn shield variant (0..2) and whether a shield overlay is active.</summary>
    public static OutfitShieldVariant ComputeOutfitShield(
        OutfitLook look, ReadOnlySpan<InventoryItem> inventory, out bool hasDrawnShield)
    {
        hasDrawnShield = false;
        var foundShield = false;

        for (var shieldType = ShieldTypeMin; shieldType <= ShieldTypeMax && !foundShield; shieldType++)
        {
            for (var i = 0; i < inventory.Length; i++)
            {
                var item = inventory[i];

                if (item.IsOccupied
                    && item.IsEquipped
                    && item.DosCategory == InventoryItem.DosCategoryArmor
                    && item.ResolveBaseType() == shieldType)
                {
                    foundShield = true;
                    break;
                }
            }
        }

        if (!foundShield || look >= OutfitLook.Mage)
            return OutfitShieldVariant.None;

        hasDrawnShield = true;
        return look == OutfitLook.Plate ? OutfitShieldVariant.Plate : OutfitShieldVariant.Plain;
    }

    /// <summary>Computes the actor's 0..9 weapon class using faithful bare-handed gauntlet lookup.</summary>
    public static byte ComputeWeaponClass(ReadOnlySpan<InventoryItem> inventory) =>
        ComputeWeaponClass(inventory, true);

    /// <summary>Computes the actor's 0..9 weapon class from equipped weapon or gauntlets.</summary>
    public static byte ComputeWeaponClass(ReadOnlySpan<InventoryItem> inventory, bool faithfulGauntletQuirk)
    {
        var weaponIdx = -1;

        for (var i = 0; i < inventory.Length; i++)
        {
            if (inventory[i].IsOccupied && inventory[i].IsEquipped && inventory[i].DosCategory == InventoryItem.DosCategoryWeapon)
            {
                weaponIdx = i;
                break;
            }
        }

        if (weaponIdx < 0)
            return ResolveUnarmedWeaponClass(inventory, faithfulGauntletQuirk);

        var weapon = inventory[weaponIdx];
        return weapon.Durability.Condition == 0xFFFF
            ? (byte)LevelTextureBank.WeaponClassSword
            : MapWeaponBaseTypeToClass(weapon.ResolveBaseType());
    }

    /// <summary>Maps a resolved weapon base type (0..17) to its classic weapon class (0..6), or 9 for unarmed.</summary>
    public static byte MapWeaponBaseTypeToClass(int baseType)
    {
        if (baseType < 0)
            return LevelTextureBank.WeaponClassBareHandsBase + 2;

        if (baseType == 0)
            return LevelTextureBank.WeaponClassStaff;

        if (baseType < 0x0B)
            return LevelTextureBank.WeaponClassSword;

        if (baseType > 0x0F)
            return LevelTextureBank.WeaponClassBow;

        if (baseType == 0x0F)
            return LevelTextureBank.WeaponClassAxe;

        return (byte)(baseType - 0x0B + 2);
    }

    /// <summary>Remaps flail and war hammer weapon classes to their drawn humanoid overlay equivalents.</summary>
    public static byte RemapDrawnWeaponClass(byte weaponClass) => weaponClass switch
    {
        3 => 2,
        4 => 5,
        _ => weaponClass,
    };

    private static byte ResolveUnarmedWeaponClass(ReadOnlySpan<InventoryItem> inventory, bool faithfulGauntletQuirk)
    {
        var gauntletKind = 2;

        if (!faithfulGauntletQuirk)
        {
            for (var i = 0; i < inventory.Length; i++)
            {
                var item = inventory[i];

                if (item.IsOccupied
                    && item.IsEquipped
                    && item.DosCategory == InventoryItem.DosCategoryArmor
                    && item.ResolveBaseType() == 1)
                {
                    gauntletKind = Math.Clamp((int)item.ArmorKind, 0, 2);
                    break;
                }
            }
        }

        return (byte)(gauntletKind + LevelTextureBank.WeaponClassBareHandsBase);
    }
}
