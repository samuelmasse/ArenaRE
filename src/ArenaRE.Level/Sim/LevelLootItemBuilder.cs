namespace ArenaRE;

/// <summary>Builds finished 19-byte weapon and armor <see cref="InventoryItem"/> records from generation templates.</summary>
public static class LevelLootItemBuilder
{
    /// <summary>Builds a finished weapon record from <paramref name="template"/> and <paramref name="basePrice"/>.</summary>
    public static InventoryItem FinishWeapon(in DosItemTemplate template, uint basePrice, in ItemTables items)
    {
        var weaponIdx = Math.Clamp((int)template.ItemType, 0, LevelLootRules.WeaponTypeCount - 1);
        InventoryItem item = default;
        item.DosFlags = InventoryItem.FlagOccupied | (InventoryItem.DosCategoryWeapon << InventoryItem.FlagCategoryShift);
        item.Metrics.RatingOrMinDmg = items.WeaponDamages[weaponIdx * 2];
        item.Metrics.MaxDmgOrSeedHi = items.WeaponDamages[weaponIdx * 2 + 1];
        item.Metrics.HandsOrCharges = items.WeaponHands[weaponIdx];

        if (template.IsMagic)
            ApplyMagicWeaponTemplate(template, items, ref item);
        else
        {
            item.IsEnchanted = false;
            item.Enchant.Material = InventoryItem.EnchantNone;
        }

        var scaled = (basePrice * 3u) >> 2;
        item.Value = scaled == 0 ? 1u : scaled;
        item.RawType = template.ItemType;

        var condCode = items.WeaponConditions[weaponIdx];
        item.Metrics.WeightOrStack = condCode;
        var cond = ItemPricingRules.ComputeInitialCondition(condCode, template.IsMagic, template.Price);
        item.Durability.Condition = cond;
        item.Durability.MaxCondition = cond;
        return item;
    }

    /// <summary>Builds a finished armor or shield record from <paramref name="template"/> and <paramref name="basePrice"/>.</summary>
    public static InventoryItem FinishArmor(in DosItemTemplate template, uint basePrice, in ItemTables items)
    {
        var armorIdx = Math.Clamp((int)template.ItemType, 0, LevelLootRules.ArmorTypeCount - 1);
        InventoryItem item = default;
        item.DosFlags = InventoryItem.FlagOccupied;
        item.RawType = template.ItemType;

        var scaled = (basePrice * 3u) >> 2;
        item.Value = scaled == 0 ? 1u : scaled;

        if (template.IsMagic)
            ApplyMagicArmorTemplate(template, armorIdx, items, ref item);
        else
            ApplyPlainArmorTemplate(template, armorIdx, items, ref item);

        if (InventoryItem.IsShieldBaseType(item.RawType))
            ApplyShieldPostPass(items, ref item);

        return item;
    }

    private static void ApplyMagicWeaponTemplate(in DosItemTemplate template, in ItemTables items, ref InventoryItem item)
    {
        item.IsEnchanted = true;
        item.Enchant = template.Enchant;

        if (template.Enchant.Material == 0)
            item.Metrics.MaxDmgOrSeedHi = (byte)((item.Metrics.MaxDmgOrSeedHi - 2) & 0xFF);
        else if (template.Enchant.Material != LevelLootRules.NoForcedByte && template.Enchant.Material < 8)
        {
            var rawBonus = items.MaterialBonuses[template.Enchant.Material];
            var dmgBonus = (byte)((ushort)(short)rawBonus / 5u);
            item.Metrics.RatingOrMinDmg = (byte)((item.Metrics.RatingOrMinDmg + dmgBonus) & 0xFF);
            item.Metrics.MaxDmgOrSeedHi = (byte)((item.Metrics.MaxDmgOrSeedHi + dmgBonus) & 0xFF);
        }
    }

    private static void ApplyMagicArmorTemplate(
        in DosItemTemplate template, int armorIdx, in ItemTables items, ref InventoryItem item)
    {
        var condCode = LevelLootRules.GetArmorConditionWord(armorIdx, InventoryItem.ArmorKindPlate, items);
        item.Metrics.WeightOrStack = condCode;
        var cond = ItemPricingRules.ComputeInitialCondition(condCode, true, template.Price);
        item.Durability.Condition = cond;
        item.Durability.MaxCondition = cond;

        item.IsEnchanted = true;
        item.Metrics.RatingOrMinDmg = 45;
        item.Enchant = template.Enchant;

        if (template.Enchant.Material != LevelLootRules.NoForcedByte && template.Enchant.Material < 8)
        {
            var bonus = LevelLootRules.GetMaterialBonusByte(template.Enchant.Material, items);
            item.Metrics.RatingOrMinDmg = (byte)((item.Metrics.RatingOrMinDmg + bonus) & 0xFF);
        }
    }

    private static void ApplyPlainArmorTemplate(
        in DosItemTemplate template, int armorIdx, in ItemTables items, ref InventoryItem item)
    {
        item.IsEnchanted = false;
        var storedKind = template.ArmorKind == InventoryItem.ArmorKindPlate
            ? InventoryItem.ArmorKindPlate
            : template.ArmorKind == InventoryItem.ArmorKindChain
                ? InventoryItem.ArmorKindChain
                : InventoryItem.ArmorKindLeather;
        var baseRating = storedKind == InventoryItem.ArmorKindPlate
            ? (byte)45
            : storedKind == InventoryItem.ArmorKindChain ? (byte)30 : (byte)15;

        item.ArmorKind = storedKind;
        var condCode = LevelLootRules.GetArmorConditionWord(armorIdx, storedKind, items);
        item.Metrics.WeightOrStack = condCode;
        var cond = ItemPricingRules.ComputeInitialCondition(condCode, false, template.Price);
        item.Durability.Condition = cond;
        item.Durability.MaxCondition = cond;
        item.Enchant.Material = storedKind;
        item.Metrics.RatingOrMinDmg = baseRating;
    }

    private static void ApplyShieldPostPass(in ItemTables items, ref InventoryItem item)
    {
        var shieldIdx = item.RawType - InventoryItem.ShieldTypeMin;
        item.Metrics.RatingOrMinDmg = items.ShieldRatings[shieldIdx];
        item.ArmorKind = 0;

        if (item.IsEnchanted && (sbyte)item.Enchant.Material != -1 && item.Enchant.Material < 8)
        {
            var bonus = LevelLootRules.GetMaterialBonusByte(item.Enchant.Material, items);
            var boosted = (byte)((item.Metrics.RatingOrMinDmg + bonus) & 0xFF);
            item.Metrics.RatingOrMinDmg = Math.Min(boosted, InventoryItem.MaxShieldRating);
        }
    }
}
