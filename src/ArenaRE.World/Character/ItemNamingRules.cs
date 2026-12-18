namespace ArenaRE;

/// <summary>Item display-name and condition-label formatting rules driven by unpacked <see cref="ExeGameTables"/>.</summary>
public static class ItemNamingRules
{
    /// <summary>Returns the condition descriptor matching unpacked <paramref name="items"/> thresholds and labels.</summary>
    public static string GetConditionLabel(in InventoryItem item, ItemTables items)
    {
        var steps = items.ConditionSteps;
        var names = items.ConditionNames;

        if (steps == null || names == null || steps.Length < 7 || names.Length < 8)
            return string.Empty;

        if (item.Durability.MaxCondition == 0)
            return names[0];

        var pct = (byte)((item.Durability.Condition * 100u) / item.Durability.MaxCondition);
        var step = 0;

        while (step < 7 && pct > steps[step])
            step++;

        return names[step];
    }

    /// <summary>Returns the formatted display name for <paramref name="item"/> using unpacked <paramref name="tables"/>.</summary>
    public static string GetDisplayName(in InventoryItem item, ExeGameTables tables) =>
        GetDisplayName(item, tables.Items, tables.Domains.WorldDomain.ClockAndPlayer.PotionGenericName);

    /// <summary>Returns the formatted display name using unpacked <paramref name="items"/> and generic potion label.</summary>
    public static string GetDisplayName(in InventoryItem item, ItemTables items, string? potionGenericName)
    {
        if (!item.IsOccupied)
            return string.Empty;

        if (item.IsArtifact)
            return FormatArtifactName(item, items);

        return item.DosCategory switch
        {
            InventoryItem.DosCategoryStack => FormatPotionName(item, items, potionGenericName),
            InventoryItem.DosCategoryAccessory => FormatAccessoryName(item, items),
            InventoryItem.DosCategoryWeapon => FormatWeaponName(item, items),
            InventoryItem.DosCategoryArmor => FormatArmorName(item, items),
            _ => string.Empty,
        };
    }

    private static string FormatArtifactName(in InventoryItem item, ItemTables items)
    {
        var artIdx = item.RawType & 0x7F;
        var artNames = items.ArtifactNames;

        if (artNames != null && (uint)artIdx < (uint)artNames.Length)
            return artNames[artIdx];

        return (uint)artIdx < (uint)ArenaCatalogs.ArtifactNames.Count
            ? ArenaCatalogs.ArtifactNames[artIdx]
            : $"Artifact #{artIdx}";
    }

    private static string FormatPotionName(in InventoryItem item, ItemTables items, string? potionGenericName)
    {
        string baseName;

        if (item.IsUnidentified)
            baseName = !string.IsNullOrEmpty(potionGenericName) ? potionGenericName : "Unidentified Potion";
        else if (items.PotionNames != null && item.SubType < items.PotionNames.Length)
            baseName = items.PotionNames[item.SubType];
        else
            baseName = (uint)item.SubType < (uint)ArenaCatalogs.Potions.Count
                ? ArenaCatalogs.Potions[item.SubType].Name
                : $"Potion #{item.SubType}";

        var count = item.StackCount;
        return count > 1 ? $"{baseName} ({count})" : baseName;
    }

    private static string FormatAccessoryName(in InventoryItem item, ItemTables items)
    {
        var kind = item.AccessoryKind;
        var typeIdx = item.SubType;

        if (kind == InventoryItem.AccessoryKindSpell)
            return FormatSpellAccessoryName(item, items, typeIdx);

        var wornName = items.BraceletAccessoryNames != null && typeIdx < items.BraceletAccessoryNames.Length
            ? items.BraceletAccessoryNames[typeIdx]
            : $"Accessory #{typeIdx}";

        if (kind == InventoryItem.AccessoryKindAttribute)
        {
            if (item.IsUnidentified || item.Enchant.Suffix == InventoryItem.EnchantNone)
                return wornName;

            var suffix = ResolveTableString(items.AttributeSuffixes, item.Enchant.Suffix);
            return string.IsNullOrEmpty(suffix) ? wornName : $"{wornName} {suffix}";
        }

        if (kind == InventoryItem.AccessoryKindArmor && !item.IsUnidentified)
        {
            var matName = ResolveMaterialName((byte)(item.Enchant.Material + 3), items);
            return string.IsNullOrEmpty(matName) ? wornName : $"{matName} {wornName}";
        }

        return wornName;
    }

    private static string FormatSpellAccessoryName(in InventoryItem item, ItemTables items, byte typeIdx)
    {
        string baseName;

        if (items.RingAccessoryNames != null && typeIdx < items.RingAccessoryNames.Length)
            baseName = items.RingAccessoryNames[typeIdx];
        else if (items.AccessoryNames != null && typeIdx < items.AccessoryNames.Length)
            baseName = items.AccessoryNames[typeIdx];
        else
            baseName = $"Accessory #{typeIdx}";

        if (item.IsUnidentified || item.Enchant.Suffix == InventoryItem.EnchantNone)
            return baseName;

        var suffix = ResolveSpellAccessorySuffix(item.Enchant.Material, item.Enchant.Suffix, items);
        return string.IsNullOrEmpty(suffix) ? baseName : $"{baseName} {suffix}";
    }

    private static string FormatWeaponName(in InventoryItem item, ItemTables items)
    {
        var baseName = items.WeaponNames != null && item.SubType < items.WeaponNames.Length
            ? items.WeaponNames[item.SubType]
            : (uint)item.SubType < (uint)ArenaCatalogs.Weapons.Count
                ? ArenaCatalogs.Weapons[item.SubType].Name
                : $"Weapon #{item.SubType}";

        if (!item.IsEnchanted || item.IsUnidentified)
            return baseName;

        var prefix = item.Enchant.Material < 8 ? $"{ResolveMaterialName(item.Enchant.Material, items)} " : string.Empty;
        var suffix = item.Enchant.Suffix != InventoryItem.EnchantNone
            ? ResolveTableString(items.WeaponSuffixes, item.Enchant.Suffix)
            : string.Empty;
        return string.IsNullOrEmpty(suffix) ? $"{prefix}{baseName}" : $"{prefix}{baseName} {suffix}";
    }

    private static string FormatArmorName(in InventoryItem item, ItemTables items)
    {
        var sub = item.SubType;

        if (!item.IsEnchanted || item.IsUnidentified)
        {
            var kindIdx = Math.Clamp((int)item.ArmorKind, 0, 2);

            if (items.ArmorNameLists != null
                && items.ArmorNameLists.Length >= 3
                && (uint)sub < (uint)items.ArmorNameLists[kindIdx].Length)
            {
                return items.ArmorNameLists[kindIdx][sub];
            }

            var plainPart = (uint)sub < (uint)ArenaCatalogs.Armors.Count
                ? ArenaCatalogs.Armors[sub].Name
                : $"Armor #{sub}";
            return InventoryItem.IsShieldBaseType(sub) ? plainPart : plainPart;
        }

        var basePart = items.ArmorPartNames != null && sub < items.ArmorPartNames.Length
            ? items.ArmorPartNames[sub]
            : (uint)sub < (uint)ArenaCatalogs.Armors.Count
                ? ArenaCatalogs.Armors[sub].Name
                : $"Armor #{sub}";

        var matPrefix = item.Enchant.Material < 8 ? $"{ResolveMaterialName(item.Enchant.Material, items)} " : string.Empty;
        var suffix = item.Enchant.Suffix != InventoryItem.EnchantNone
            ? ResolveTableString(items.ArmorSuffixes, item.Enchant.Suffix)
            : string.Empty;
        return string.IsNullOrEmpty(suffix) ? $"{matPrefix}{basePart}" : $"{matPrefix}{basePart} {suffix}";
    }

    private static string ResolveMaterialName(byte material, ItemTables items) =>
        items.MaterialNames != null && material < items.MaterialNames.Length
            ? items.MaterialNames[material]
            : material < ArenaCatalogs.Materials.Count
                ? ArenaCatalogs.Materials[material].Name
                : string.Empty;

    private static string ResolveSpellAccessorySuffix(byte ringGroup, byte suffixIdx, ItemTables items) =>
        ringGroup switch
        {
            0 => ResolveTableString(items.RingSuffixes0, suffixIdx),
            1 => ResolveTableString(items.RingSuffixes1, suffixIdx),
            _ => ResolveTableString(items.RingSuffixes2, suffixIdx),
        };

    private static string ResolveTableString(string[]? table, byte index) =>
        table != null && index < table.Length ? table[index] : string.Empty;
}
