namespace ArenaRE;

/// <summary>Pure item valuation, carried-weight summation, and initial durability rules.</summary>
public static class ItemPricingRules
{
    /// <summary>Computes initial item condition from encoded weight/condition word and magic template price.</summary>
    public static ushort ComputeInitialCondition(ushort weightCode, bool isMagic, uint templatePrice)
    {
        ushort health = weightCode switch
        {
            0x0080 => 50,
            0x0040 => 25,
            _ => (ushort)((weightCode >> 8) * 100),
        };

        if (!isMagic)
            return health;

        if (templatePrice > InventoryItem.MaxMagicCondition)
            return InventoryItem.MaxMagicCondition;

        return (ushort)templatePrice > health ? (ushort)templatePrice : health;
    }

    /// <summary>Sums carried weapon and armor integer weights across occupied slots up to the first empty slot.</summary>
    public static ushort ComputeCarriedWeight(ReadOnlySpan<InventoryItem> slots)
    {
        ushort total = 0;

        for (var i = 0; i < slots.Length; i++)
        {
            var item = slots[i];

            if (!item.IsOccupied)
                break;

            var cat = item.DosCategory;
            var weight = item.Metrics.WeightOrStack;

            if (cat != InventoryItem.DosCategoryStack
                && cat != InventoryItem.DosCategoryAccessory
                && weight >= 0x0100)
            {
                var swapped = (ushort)((weight >> 8) | (weight << 8));
                total = (ushort)(total + swapped);
            }
        }

        return total;
    }

    /// <summary>Computes the condition-scaled gold value of <paramref name="item"/>.</summary>
    public static uint GetGoldValue(in InventoryItem item, ExeGameTables tables)
    {
        if (!item.IsOccupied)
            return 0;

        if (item.IsArtifact)
            return item.Value > 0 ? item.Value : InventoryItem.ArtifactGoldValue;

        var unitVal = item.Value > 0 ? item.Value : GetBaseCatalogPrice(item, tables);

        if (item.DosCategory == InventoryItem.DosCategoryStack)
            return unitVal * (uint)item.StackCount;

        if (item.DosCategory == InventoryItem.DosCategoryAccessory)
            return unitVal;

        if (item.Durability.Condition == 0)
            return 0;

        if (item.Durability.MaxCondition == 0)
            return unitVal;

        var scaled = (uint)(((ulong)item.Durability.Condition * unitVal) / item.Durability.MaxCondition);
        return scaled == 0 ? 1u : scaled;
    }

    /// <summary>Computes the canonical catalog unit price for <paramref name="item"/> from <paramref name="tables"/>.</summary>
    public static uint GetBaseCatalogPrice(in InventoryItem item, ExeGameTables tables)
    {
        if (!item.IsOccupied)
            return 0;

        if (item.IsArtifact)
            return InventoryItem.ArtifactGoldValue;

        return item.DosCategory switch
        {
            InventoryItem.DosCategoryStack => GetPotionBasePrice(item.SubType, tables.Items),
            InventoryItem.DosCategoryAccessory => GetAccessoryBasePrice(item, tables.Shops),
            InventoryItem.DosCategoryWeapon => GetWeaponCatalogPrice(item, tables.Items),
            InventoryItem.DosCategoryArmor => GetArmorCatalogPrice(item, tables.Items),
            _ => item.Value,
        };
    }

    private static uint GetPotionBasePrice(byte subType, ItemTables items) =>
        items.PotionPrices != null && subType < items.PotionPrices.Length
            ? items.PotionPrices[subType]
            : (uint)ArenaCatalogs.GetPotion(subType).BasePrice;

    private static uint GetAccessoryBasePrice(in InventoryItem item, ShopTables shops)
    {
        uint tmplPrice = 0;
        var subKind = (int)item.SubType;

        if (item.AccessoryKind == InventoryItem.AccessoryKindSpell)
            tmplPrice = GetSpellAccessoryTemplatePrice(item, shops, subKind);
        else if (item.AccessoryKind == InventoryItem.AccessoryKindAttribute)
        {
            if (shops.Kind1SubKindPrices != null
                && shops.Kind1TypePrices != null
                && (uint)subKind < (uint)shops.Kind1SubKindPrices.Length
                && item.Enchant.Suffix < shops.Kind1TypePrices.Length)
            {
                tmplPrice = (uint)shops.Kind1TypePrices[item.Enchant.Suffix] + shops.Kind1SubKindPrices[subKind];
            }
        }
        else if (item.AccessoryKind == InventoryItem.AccessoryKindArmor
            && shops.Kind2GradePrices != null
            && item.Enchant.Material < shops.Kind2GradePrices.Length)
        {
            tmplPrice = (ushort)(shops.Kind2GradePrices[item.Enchant.Material] * 50u);
        }

        return (tmplPrice >> 2) * 3u;
    }

    private static uint GetSpellAccessoryTemplatePrice(in InventoryItem item, ShopTables shops, int subKind)
    {
        if (shops.TrinketBasePrices == null || (uint)subKind >= (uint)shops.TrinketBasePrices.Length)
            return 0;

        uint tmplPrice = shops.TrinketBasePrices[subKind];
        var unitPrices = item.Enchant.Material switch
        {
            0 => shops.TrinketVar0UnitPrices,
            1 => shops.TrinketVar1UnitPrices,
            _ => shops.TrinketVar2UnitPrices,
        };

        if (unitPrices != null && item.Enchant.Suffix < unitPrices.Length)
            tmplPrice += (ushort)(item.Metrics.HandsOrCharges * unitPrices[item.Enchant.Suffix]);

        return tmplPrice;
    }

    private static uint GetWeaponCatalogPrice(in InventoryItem item, ItemTables items)
    {
        uint tmpl = items.WeaponPrices != null && item.SubType < items.WeaponPrices.Length
            ? items.WeaponPrices[item.SubType]
            : (uint)ArenaCatalogs.GetWeapon(item.SubType).BasePrice;

        if (item.IsEnchanted)
        {
            if (item.Enchant.Material < 8)
            {
                var matMul = GetMaterialPriceMul(item.Enchant.Material, items);
                var scaled = ((uint)matMul * (tmpl & 0xFFFFu)) >> 2;
                tmpl = scaled == 0 ? 1u : scaled;
            }

            if (item.Enchant.Suffix < 14
                && items.WeaponEnchantPrices != null
                && item.Enchant.Suffix < items.WeaponEnchantPrices.Length)
            {
                tmpl += items.WeaponEnchantPrices[item.Enchant.Suffix];
            }
        }

        return Math.Max(1u, (tmpl * 3u) >> 2);
    }

    private static uint GetArmorCatalogPrice(in InventoryItem item, ItemTables items)
    {
        var idx = Math.Clamp((int)item.SubType, 0, ArenaCatalogs.Armors.Count - 1);
        var kind = item.IsEnchanted ? InventoryItem.ArmorKindPlate : item.ArmorKind;
        uint tmpl = GetArmorBasePrice(idx, kind, items);

        if (item.IsEnchanted)
        {
            if (item.Enchant.Material < 8)
            {
                var matMul = GetMaterialPriceMul(item.Enchant.Material, items);
                var scaled = ((uint)matMul * (tmpl & 0xFFFFu)) >> 2;
                tmpl = scaled == 0 ? 1u : scaled;
            }

            if (item.Enchant.Suffix < 14
                && items.ArmorEnchantPrices != null
                && item.Enchant.Suffix < items.ArmorEnchantPrices.Length)
            {
                tmpl += items.ArmorEnchantPrices[item.Enchant.Suffix];
            }
        }

        return Math.Max(1u, (tmpl * 3u) >> 2);
    }

    internal static ushort GetMaterialPriceMul(byte material, ItemTables items) =>
        items.MaterialPrices != null && material < items.MaterialPrices.Length
            ? items.MaterialPrices[material]
            : (ushort)ArenaCatalogs.GetMaterial(material).PriceMul;

    internal static sbyte GetMaterialBonus(byte material, ItemTables items) =>
        items.MaterialBonuses != null && material < items.MaterialBonuses.Length
            ? items.MaterialBonuses[material]
            : (sbyte)ArenaCatalogs.GetMaterial(material).AcBonus;

    internal static uint GetArmorBasePrice(int armorIdx, byte armorKind, ItemTables items)
    {
        var table = armorKind switch
        {
            InventoryItem.ArmorKindPlate => items.ArmorPlatePrices,
            InventoryItem.ArmorKindChain => items.ArmorChainPrices,
            _ => items.ArmorLeatherPrices,
        };

        if (table != null && (uint)armorIdx < (uint)table.Length)
            return table[armorIdx];

        var def = ArenaCatalogs.Armors[Math.Clamp(armorIdx, 0, ArenaCatalogs.Armors.Count - 1)];
        return (uint)(armorKind switch
        {
            InventoryItem.ArmorKindPlate => def.Prices.Plate,
            InventoryItem.ArmorKindChain => def.Prices.Chain,
            _ => def.Prices.Leather,
        });
    }
}
