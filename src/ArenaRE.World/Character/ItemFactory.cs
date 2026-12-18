namespace ArenaRE;

/// <summary>Factory functions constructing plain and enchanted weapons, armor, shields, and potions.</summary>
public static class ItemFactory
{
    /// <summary>Creates a plain (non-magical) weapon.</summary>
    public static InventoryItem CreatePlainWeapon(byte weaponType) => CreatePlainWeapon(weaponType, false);

    /// <summary>Creates a plain (non-magical) weapon with optional equipped state.</summary>
    public static InventoryItem CreatePlainWeapon(byte weaponType, bool equipped) =>
        CreateWeapon(weaponType, InventoryItem.EnchantNone, equipped);

    /// <summary>Creates a weapon from <see cref="ArenaCatalogs.Weapons"/> with specified material and equipped flag.</summary>
    public static InventoryItem CreateWeapon(byte weaponType, byte material, bool equipped)
    {
        var def = ArenaCatalogs.GetWeapon(weaponType);
        var weight88 = (ushort)(def.WeightHalfKg << 7);
        var minDmg = (byte)def.Damage.Min;
        var maxDmg = (byte)def.Damage.Max;
        var hasMaterial = material < ArenaCatalogs.Materials.Count;
        var templatePrice = (uint)def.BasePrice;

        if (hasMaterial)
        {
            var mat = ArenaCatalogs.Materials[material];
            templatePrice = Math.Max(1u, ((uint)mat.PriceMul * (uint)def.BasePrice) >> 2);

            if (material == 0)
                maxDmg = (byte)Math.Max(minDmg, maxDmg - 2);
            else
            {
                var dmgBonus = (byte)((ushort)(short)mat.AcBonus / 5u);
                minDmg = (byte)(minDmg + dmgBonus);
                maxDmg = (byte)(maxDmg + dmgBonus);
            }
        }

        var finalPrice = Math.Max(1u, (templatePrice * 3u) >> 2);
        var maxCond = ItemPricingRules.ComputeInitialCondition(weight88, hasMaterial, templatePrice);
        var flags = BuildFlags(InventoryItem.DosCategoryWeapon, 0, hasMaterial, false, equipped);

        return new()
        {
            RawType = (byte)(def.Id & 0x7F),
            DosFlags = flags,
            Value = finalPrice,
            Metrics = new()
            {
                WeightOrStack = weight88,
                HandsOrCharges = (byte)def.Hands,
                RatingOrMinDmg = minDmg,
                MaxDmgOrSeedHi = maxDmg,
            },
            Durability = new() { Condition = maxCond, MaxCondition = maxCond },
            Enchant = new()
            {
                Suffix = InventoryItem.EnchantNone,
                Material = hasMaterial ? material : InventoryItem.EnchantNone,
                Payload = 0,
                TargetAttr = InventoryItem.EnchantAttrNone,
            },
        };
    }

    /// <summary>Creates an enchanted weapon populated from unpacked <paramref name="tables"/>.</summary>
    public static InventoryItem CreateEnchantedWeapon(
        byte weaponType,
        byte material,
        byte enchantSuffix,
        ExeGameTables tables)
    {
        var items = tables.Items;
        var idx = Math.Clamp((int)weaponType, 0, 17);
        var hands = items.WeaponHands[idx];
        var weight88 = items.WeaponConditions[idx];
        var minDmg = items.WeaponDamages[idx * 2];
        var maxDmg = items.WeaponDamages[idx * 2 + 1];
        uint tmplPrice = items.WeaponPrices[idx];

        var hasMat = material < 8;
        var hasEnch = enchantSuffix < 14;
        var isMagic = hasMat || hasEnch;

        if (hasMat)
            ApplyWeaponMaterial(items, material, ref tmplPrice, ref minDmg, ref maxDmg);

        byte enchVal = 0;
        byte enchAttr = 0;

        if (hasEnch)
            ApplyEnchantment(items.WeaponEnchantPrices, items.WeaponEnchantSpells, enchantSuffix, ref tmplPrice, out enchVal, out enchAttr);

        var finalPrice = Math.Max(1u, (tmplPrice * 3u) >> 2);
        var maxCond = ItemPricingRules.ComputeInitialCondition(weight88, isMagic, tmplPrice);
        var flags = BuildFlags(InventoryItem.DosCategoryWeapon, 0, isMagic, false, false);

        return new()
        {
            RawType = (byte)idx,
            DosFlags = flags,
            Value = finalPrice,
            Metrics = new()
            {
                WeightOrStack = weight88,
                HandsOrCharges = hands,
                RatingOrMinDmg = minDmg,
                MaxDmgOrSeedHi = maxDmg,
            },
            Durability = new() { Condition = maxCond, MaxCondition = maxCond },
            Enchant = new()
            {
                Suffix = hasEnch ? enchantSuffix : InventoryItem.EnchantNone,
                Material = hasMat ? material : InventoryItem.EnchantNone,
                Payload = enchVal,
                TargetAttr = enchAttr,
            },
        };
    }

    /// <summary>Creates a plain (non-magical) armor piece of the specified kind (Plate/Chain/Leather).</summary>
    public static InventoryItem CreatePlainArmor(byte armorSlot, byte armorKind) =>
        CreatePlainArmor(armorSlot, armorKind, false);

    /// <summary>Creates a plain (non-magical) armor piece of the specified kind and equipped flag.</summary>
    public static InventoryItem CreatePlainArmor(byte armorSlot, byte armorKind, bool equipped)
    {
        var idx = Math.Clamp((int)armorSlot, 0, ArenaCatalogs.Armors.Count - 1);
        var def = ArenaCatalogs.Armors[idx];
        var isShield = InventoryItem.IsShieldBaseType(idx);
        var storedKind = (byte)Math.Clamp((int)armorKind, InventoryItem.ArmorKindPlate, InventoryItem.ArmorKindLeather);
        var weightKg = storedKind switch
        {
            InventoryItem.ArmorKindPlate => def.Weights.Plate,
            InventoryItem.ArmorKindChain => def.Weights.Chain,
            _ => def.Weights.Leather,
        };
        var weight88 = (ushort)(weightKg << 8);
        var basePrice = (uint)(storedKind switch
        {
            InventoryItem.ArmorKindPlate => def.Prices.Plate,
            InventoryItem.ArmorKindChain => def.Prices.Chain,
            _ => def.Prices.Leather,
        });
        var rating = isShield
            ? (byte)def.BaseAc
            : storedKind == InventoryItem.ArmorKindPlate ? (byte)45
                : storedKind == InventoryItem.ArmorKindChain ? (byte)30 : (byte)15;
        var storedMaterial = storedKind;

        if (isShield)
            storedKind = 0;

        var finalPrice = Math.Max(1u, (basePrice * 3u) >> 2);
        var maxCond = ItemPricingRules.ComputeInitialCondition(weight88, false, basePrice);
        var flags = BuildFlags(InventoryItem.DosCategoryArmor, storedKind, false, false, equipped);

        return new()
        {
            RawType = (byte)idx,
            DosFlags = flags,
            Value = finalPrice,
            Metrics = new() { WeightOrStack = weight88, RatingOrMinDmg = rating },
            Durability = new() { Condition = maxCond, MaxCondition = maxCond },
            Enchant = new()
            {
                Suffix = InventoryItem.EnchantNone,
                Material = storedMaterial,
                Payload = 0,
                TargetAttr = InventoryItem.EnchantAttrNone,
            },
        };
    }

    /// <summary>Creates an enchanted armor piece or shield populated from unpacked <paramref name="tables"/>.</summary>
    public static InventoryItem CreateEnchantedArmor(
        byte armorSlot,
        byte material,
        byte enchantSuffix,
        ExeGameTables tables)
    {
        var items = tables.Items;
        var idx = Math.Clamp((int)armorSlot, 0, 10);
        var isShield = InventoryItem.IsShieldBaseType(idx);
        var hasMat = material < 8;
        var hasEnch = enchantSuffix < 14;
        var isMagic = hasMat || hasEnch;

        var weight88 = items.ArmorPlateConditions[idx];
        var tmplPrice = ItemPricingRules.GetArmorBasePrice(idx, InventoryItem.ArmorKindPlate, items);

        if (hasMat)
        {
            var matMul = ItemPricingRules.GetMaterialPriceMul(material, items);
            var scaled = ((uint)matMul * (tmplPrice & 0xFFFFu)) >> 2;
            tmplPrice = scaled == 0 ? 1u : scaled;
        }

        byte enchVal = 0;
        byte enchAttr = 0;

        if (hasEnch)
            ApplyEnchantment(items.ArmorEnchantPrices, items.ArmorEnchantSpells, enchantSuffix, ref tmplPrice, out enchVal, out enchAttr);

        var rating = ComputeEnchantedArmorRating(items, idx, isShield, hasMat, material);
        var finalPrice = Math.Max(1u, (tmplPrice * 3u) >> 2);
        var maxCond = ItemPricingRules.ComputeInitialCondition(weight88, isMagic, tmplPrice);
        var flags = BuildFlags(InventoryItem.DosCategoryArmor, 0, isMagic, false, false);

        return new()
        {
            RawType = (byte)idx,
            DosFlags = flags,
            Value = finalPrice,
            Metrics = new() { WeightOrStack = weight88, RatingOrMinDmg = rating },
            Durability = new() { Condition = maxCond, MaxCondition = maxCond },
            Enchant = new()
            {
                Suffix = hasEnch ? enchantSuffix : InventoryItem.EnchantNone,
                Material = hasMat ? material : InventoryItem.EnchantNone,
                Payload = enchVal,
                TargetAttr = enchAttr,
            },
        };
    }

    /// <summary>Creates a single identified potion matching <see cref="ArenaCatalogs.Potions"/>.</summary>
    public static InventoryItem CreatePotion(byte potionKind) => CreatePotion(potionKind, 1, false);

    /// <summary>Creates an identified potion stack matching <see cref="ArenaCatalogs.Potions"/>.</summary>
    public static InventoryItem CreatePotion(byte potionKind, int stackCount) => CreatePotion(potionKind, stackCount, false);

    /// <summary>Creates a potion stack with explicit identification state.</summary>
    public static InventoryItem CreatePotion(byte potionKind, int stackCount, bool unidentified)
    {
        var def = ArenaCatalogs.GetPotion(potionKind);
        var flags = BuildFlags(InventoryItem.DosCategoryStack, 0, true, unidentified, false);

        return new()
        {
            RawType = (byte)(def.Id & 0x7F),
            DosFlags = flags,
            Value = (uint)def.BasePrice,
            Metrics = new()
            {
                WeightOrStack = (ushort)Math.Clamp(stackCount - 1, 0, 255),
                HandsOrCharges = 1,
            },
            Durability = new() { Condition = 1, MaxCondition = 1 },
            Enchant = new()
            {
                Suffix = InventoryItem.EnchantNone,
                Material = InventoryItem.EnchantNone,
                Payload = (byte)def.SpellId,
                TargetAttr = InventoryItem.EnchantAttrNone,
            },
        };
    }

    internal static byte BuildFlags(byte dosCategory, byte kind, bool isMagic, bool unidentified, bool equipped)
    {
        var flags = (byte)(InventoryItem.FlagOccupied
            | ((dosCategory & 0x03) << InventoryItem.FlagCategoryShift)
            | ((kind & 0x03) << InventoryItem.FlagKindShift));

        if (isMagic)
            flags |= InventoryItem.FlagEnchanted;

        if (unidentified)
            flags |= InventoryItem.FlagUnidentified;

        if (equipped)
            flags |= InventoryItem.FlagEquipped;

        return flags;
    }

    private static void ApplyWeaponMaterial(
        ItemTables items,
        byte material,
        ref uint tmplPrice,
        ref byte minDmg,
        ref byte maxDmg)
    {
        var matMul = ItemPricingRules.GetMaterialPriceMul(material, items);
        var scaled = ((uint)matMul * (tmplPrice & 0xFFFFu)) >> 2;
        tmplPrice = scaled == 0 ? 1u : scaled;

        if (material == 0)
            maxDmg = (byte)(maxDmg - 2);
        else
        {
            var matBonus = ItemPricingRules.GetMaterialBonus(material, items);
            var dmgBonus = (byte)((ushort)(short)matBonus / 5u);
            minDmg = (byte)(minDmg + dmgBonus);
            maxDmg = (byte)(maxDmg + dmgBonus);
        }
    }

    private static void ApplyEnchantment(
        ushort[] prices,
        byte[] spells,
        byte enchantSuffix,
        ref uint tmplPrice,
        out byte enchVal,
        out byte enchAttr)
    {
        tmplPrice += prices[enchantSuffix];
        var spellByte = spells[enchantSuffix];

        if (spellByte == InventoryItem.EnchantNone)
        {
            enchVal = 0;
            enchAttr = enchantSuffix;
        }
        else
        {
            enchVal = spellByte;
            enchAttr = InventoryItem.EnchantAttrNone;
        }
    }

    private static byte ComputeEnchantedArmorRating(
        ItemTables items,
        int idx,
        bool isShield,
        bool hasMat,
        byte material)
    {
        if (isShield)
        {
            var baseShield = items.ShieldRatings[idx - InventoryItem.ShieldTypeMin];
            return hasMat
                ? Math.Min(
                    InventoryItem.MaxShieldRating,
                    (byte)(baseShield + (byte)ItemPricingRules.GetMaterialBonus(material, items)))
                : baseShield;
        }

        return hasMat
            ? (byte)(45 + (byte)ItemPricingRules.GetMaterialBonus(material, items))
            : (byte)45;
    }
}
