namespace ArenaRE;

/// <summary>Generates plain and magical weapons and armor pieces from the loaded executable item tables.</summary>
[Level]
public class LevelLootEquipmentRoller(AppArenaContent content)
{
    /// <summary>Generates a plain weapon item eligible for <paramref name="level"/>.</summary>
    public bool TryGenerateLootWeapon(byte level, byte forcedType, ArenaRng rng, out InventoryItem item)
    {
        item = default;
        DosItemTemplate tmpl = default;
        var items = content.Catalog.Tables.Items;
        var effectiveLevel = level;
        var cycle = new LootRngCycleDetector(rng);

        while (true)
        {
            int weaponType;

            if (forcedType == LevelLootRules.NoForcedByte)
            {
                if (!LevelLootRules.AnyMinLevelAllowed(items.WeaponMinLevels, LevelLootRules.WeaponTypeCount, effectiveLevel))
                    return false;

                weaponType = rng.Range(0, LevelLootRules.WeaponTypeCount);
            }
            else
            {
                effectiveLevel = LevelLootRules.ForcedLevelOverride;
                weaponType = forcedType;
            }

            tmpl.IsWeapon = true;
            var clamped = Math.Clamp(weaponType, 0, LevelLootRules.WeaponTypeCount - 1);

            if (effectiveLevel >= items.WeaponMinLevels[clamped])
            {
                tmpl.ItemType = (byte)weaponType;
                tmpl.Price = items.WeaponPrices[clamped];
                break;
            }

            if (forcedType != LevelLootRules.NoForcedByte || cycle.CheckCycled(rng))
                return false;
        }

        item = LevelLootItemBuilder.FinishWeapon(tmpl, tmpl.Price, items);
        return true;
    }

    /// <summary>Generates a plain armor or shield item eligible for <paramref name="level"/>.</summary>
    public bool TryGenerateLootArmor(byte level, byte forcedType, byte forcedArmorKind, ArenaRng rng, out InventoryItem item)
    {
        item = default;
        DosItemTemplate tmpl = default;

        if (!TryPickArmorKind(ref tmpl, level, forcedType, forcedArmorKind, rng))
            return false;

        item = LevelLootItemBuilder.FinishArmor(tmpl, tmpl.Price, content.Catalog.Tables.Items);
        return true;
    }

    /// <summary>Generates a magical weapon item eligible for <paramref name="level"/>.</summary>
    public bool TryGenerateLootMagicWeapon(byte level, ushort forcedType, ArenaRng rng, out InventoryItem item)
    {
        item = default;
        var effectiveLevel = forcedType != LevelLootRules.NoForcedWord ? LevelLootRules.ForcedLevelOverride : level;

        if (!TryBuildMagicWeaponTemplate(effectiveLevel, forcedType, rng, out var tmpl))
            return false;

        item = LevelLootItemBuilder.FinishWeapon(tmpl, tmpl.Price, content.Catalog.Tables.Items);
        return true;
    }

    /// <summary>Generates a magical armor or shield item eligible for <paramref name="level"/>.</summary>
    public bool TryGenerateLootMagicArmor(byte level, ushort forcedType, ArenaRng rng, out InventoryItem item)
    {
        item = default;

        if (!TryBuildMagicArmorTemplate(level, forcedType, rng, out var tmpl))
            return false;

        item = LevelLootItemBuilder.FinishArmor(tmpl, tmpl.Price, content.Catalog.Tables.Items);
        return true;
    }

    /// <summary>Scales a looted equipment item's current and max condition using the encounter condition table.</summary>
    public bool ScaleLootCondition(ref InventoryItem item, ArenaRng rng)
    {
        var rolled = (byte)rng.Range(0, 7);
        var enc = content.Catalog.Tables.Encounters;
        var steps = enc.LootConditionSteps;
        var pcts = enc.LootConditionPct;
        var stepIdx = 0;

        while (stepIdx < steps.Length && rolled > steps[stepIdx])
            stepIdx++;

        if (stepIdx >= pcts.Length)
            return false;

        var scaled = (ushort)((item.Durability.MaxCondition / 100u) * pcts[stepIdx]);

        if (scaled == 0)
            scaled = 1;

        item.Durability.MaxCondition = scaled;
        item.Durability.Condition = scaled;
        return true;
    }

    private bool TryBuildMagicWeaponTemplate(byte itemLevel, ushort forcedType, ArenaRng rng, out DosItemTemplate template)
    {
        template = default;
        template.IsWeapon = true;
        var useForced = forcedType != LevelLootRules.NoForcedWord;
        var items = content.Catalog.Tables.Items;
        var weaponType = forcedType;
        byte dedupKey = 0;
        var cycle = new LootRngCycleDetector(rng);

        while (true)
        {
            if (!useForced)
            {
                if (!LevelLootRules.AnyMinLevelAllowed(items.WeaponMinLevels, LevelLootRules.WeaponTypeCount, itemLevel))
                    return false;

                dedupKey = 10;
                weaponType = rng.Range(0, LevelLootRules.WeaponTypeCount);
            }

            var triedForced = useForced;
            useForced = false;
            var minLvl = items.WeaponMinLevels[Math.Clamp((int)weaponType, 0, LevelLootRules.WeaponTypeCount - 1)];

            if (itemLevel >= minLvl)
                break;

            if (!triedForced && cycle.CheckCycled(rng))
                return false;
        }

        dedupKey = (byte)((dedupKey + weaponType) & 0xFF);
        template.IsMagic = true;
        template.IsWeapon = true;
        template.ItemType = (byte)weaponType;
        template.Price = items.WeaponPrices[Math.Clamp((int)weaponType, 0, LevelLootRules.WeaponTypeCount - 1)];
        return RollMagicQuality(ref template, ref dedupKey, itemLevel, rng);
    }

    private bool TryBuildMagicArmorTemplate(byte itemLevel, ushort forcedType, ArenaRng rng, out DosItemTemplate template)
    {
        template = default;
        var useForced = forcedType != LevelLootRules.NoForcedWord;
        var items = content.Catalog.Tables.Items;
        var armorType = forcedType;
        byte dedupKey;
        var cycle = new LootRngCycleDetector(rng);

        while (true)
        {
            if (!useForced)
            {
                if (!LevelLootRules.AnyMinLevelAllowed(items.ArmorMagicMinLevels, LevelLootRules.ArmorTypeCount, itemLevel))
                    return false;

                armorType = rng.Range(0, LevelLootRules.ArmorTypeCount);
            }

            var triedForced = useForced;
            useForced = false;
            dedupKey = 100;
            var minLvl = items.ArmorMagicMinLevels[Math.Clamp((int)armorType, 0, LevelLootRules.ArmorTypeCount - 1)];

            if (minLvl <= itemLevel)
                break;

            if (!triedForced && cycle.CheckCycled(rng))
                return false;
        }

        dedupKey = (byte)((dedupKey + armorType) & 0xFF);
        template.ItemType = (byte)armorType;
        template.Price = LevelLootRules.GetArmorBasePrice(armorType, InventoryItem.ArmorKindPlate, items);
        template.IsMagic = true;
        return RollMagicQuality(ref template, ref dedupKey, itemLevel, rng);
    }

    private bool RollMagicQuality(ref DosItemTemplate template, ref byte dedupKey, byte itemLevel, ArenaRng rng)
    {
        var rolled = (byte)rng.Range(1, 11);
        var tier = (LootQualityTier)LevelLootRules.CountThresholdSteps(content.Catalog.Tables.Items.QualitySteps, 2, rolled);

        if (tier == LootQualityTier.MaterialOnly)
        {
            RollMaterial(ref template, ref dedupKey, rng);
            return true;
        }

        if (tier == LootQualityTier.EnchantOnly)
            return RollEnchantment(ref template, ref dedupKey, itemLevel, false, rng);

        RollMaterial(ref template, ref dedupKey, rng);
        return RollEnchantment(ref template, ref dedupKey, itemLevel, true, rng);
    }

    private void RollMaterial(ref DosItemTemplate template, ref byte dedupKey, ArenaRng rng)
    {
        var items = content.Catalog.Tables.Items;
        dedupKey = (byte)((dedupKey + 10) & 0xFF);
        template.Enchant.Suffix = InventoryItem.EnchantNone;

        var rolled = (byte)rng.Range(1, 100);
        var material = LevelLootRules.CountThresholdSteps(items.MaterialSteps, 7, rolled);
        dedupKey = (byte)((dedupKey + material) & 0xFF);
        template.Enchant.Material = (byte)material;

        var priceFactor = items.MaterialPrices[material];
        var scaledPrice = ((uint)priceFactor * (template.Price & 0xFFFFu)) >> 2;
        template.Price = scaledPrice == 0 ? 1u : scaledPrice;
    }

    private bool RollEnchantment(
        ref DosItemTemplate template, ref byte dedupKey, byte itemLevel, bool keepMaterial, ArenaRng rng)
    {
        if (!keepMaterial)
        {
            template.Enchant.Material = InventoryItem.EnchantNone;
            dedupKey = (byte)((dedupKey + 0x14) & 0xFF);
        }

        var items = content.Catalog.Tables.Items;
        var minLevels = template.IsWeapon ? items.WeaponEnchantMinLevels : items.ArmorEnchantMinLevels;
        var prices = template.IsWeapon ? items.WeaponEnchantPrices : items.ArmorEnchantPrices;
        var spells = template.IsWeapon ? items.WeaponEnchantSpells : items.ArmorEnchantSpells;

        if (!LevelLootRules.TryRollAllowedIndex(minLevels, LevelLootRules.EnchantCount, itemLevel, rng, out var enchantId))
            return false;

        dedupKey = (byte)((dedupKey + enchantId) & 0xFF);
        template.Enchant.Suffix = (byte)enchantId;
        template.Price += prices[enchantId];

        var spellByte = spells[enchantId];

        if (spellByte == LevelLootRules.NoForcedByte)
            template.Enchant.TargetAttr = (byte)enchantId;
        else
        {
            template.Enchant.Payload = spellByte;
            template.Enchant.TargetAttr = InventoryItem.EnchantAttrNone;
        }

        return true;
    }

    private bool TryPickArmorKind(
        ref DosItemTemplate template, byte itemLevel, byte forcedType, byte forcedArmorKind, ArenaRng rng)
    {
        template.IsWeapon = false;
        rng.Range(0, 3);
        var kind = forcedArmorKind == LevelLootRules.NoForcedByte ? InventoryItem.ArmorKindPlate : forcedArmorKind;

        if (kind >= 3)
            return false;

        template.ArmorKind = kind;
        return TryPickArmor(ref template, itemLevel, forcedType, kind, rng);
    }

    private bool TryPickArmor(ref DosItemTemplate template, byte itemLevel, byte forcedType, byte armorKind, ArenaRng rng)
    {
        var items = content.Catalog.Tables.Items;
        var minLevels = LevelLootRules.GetArmorMinLevelsForKind(armorKind, items);
        var effectiveLevel = forcedType != LevelLootRules.NoForcedByte ? LevelLootRules.ForcedLevelOverride : itemLevel;
        int armorType = forcedType != LevelLootRules.NoForcedByte ? forcedType : rng.Range(0, LevelLootRules.ArmorTypeCount);

        for (var step = 0; step < LevelLootRules.ArmorTypeCount; step++)
        {
            var clamped = armorType % LevelLootRules.ArmorTypeCount;

            if (effectiveLevel >= minLevels[clamped])
            {
                template.ItemType = (byte)clamped;
                template.Price = LevelLootRules.GetArmorBasePrice(clamped, armorKind, items);
                return true;
            }

            if (forcedType != LevelLootRules.NoForcedByte)
                return true;

            armorType++;
        }

        return false;
    }
}
