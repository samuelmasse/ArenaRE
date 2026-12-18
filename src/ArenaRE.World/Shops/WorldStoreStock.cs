namespace ArenaRE;

/// <summary>Generates deterministic Equipment Store plain and magic weapon/armor stock catalogs.</summary>
[World]
public class WorldStoreStock(
    AppArenaContent content,
    ArenaRng rng,
    WorldShopPricing pricing,
    WorldShopRolls rolls)
{
    /// <summary>Deterministically generates an Equipment Store's plain and magic stock using classic rules.</summary>
    public StoreStockCatalog GenerateStoreStock(uint shopSeed, byte cityType) =>
        GenerateStoreStock(shopSeed, cityType, false);

    /// <summary>Deterministically generates an Equipment Store's plain and magic stock.</summary>
    public StoreStockCatalog GenerateStoreStock(uint shopSeed, byte cityType, bool fixKnightShield)
    {
        var savedSeed = rng.Seed;
        rng.Seed = shopSeed == 0u ? 1u : shopSeed;
        var catalog = GenerateStoreStockCore(cityType, fixKnightShield);
        rng.Seed = savedSeed;
        return catalog;
    }

    private StoreStockCatalog GenerateStoreStockCore(byte cityType, bool fixKnightShield)
    {
        var classDef = rolls.ResolvePlayerClassDef();
        var profile = rolls.RollShopProfile(ShopRules.BuildingKindStore, cityType);
        var weapons = new List<StoreStockEntry>();
        var armor = new List<StoreStockEntry>();

        for (byte kind = 0; kind < 3; kind++)
            AppendPlainArmorKind(armor, profile.ShopLevel, kind, classDef, fixKnightShield);

        AppendPlainWeapons(weapons, profile.ShopLevel, classDef, fixKnightShield);

        if (profile.ShopLevel >= ShopRules.MinStoreMagicLevel)
            AppendMagicStock(weapons, armor, profile.ShopLevel, classDef, fixKnightShield);

        ShopRules.SortStoreTemplates(weapons);
        ShopRules.SortStoreTemplates(armor);
        return new(profile, weapons, armor);
    }

    private void AppendMagicStock(
        List<StoreStockEntry> weapons,
        List<StoreStockEntry> armor,
        byte shopLevel,
        ClassDef classDef,
        bool fixKnightShield)
    {
        var usedKeys = new List<byte>(ShopRules.MaxMagicStockRetries);

        for (var iter = 0; iter < shopLevel; iter++)
        {
            if (rng.Range(0, 2) != 0)
                TryRollShopMagicWeapon(weapons, shopLevel, usedKeys, classDef, fixKnightShield);
            else
                TryRollShopMagicArmor(armor, shopLevel, usedKeys, classDef, fixKnightShield);
        }
    }

    private void AppendPlainArmorKind(
        List<StoreStockEntry> armorOut,
        byte shopLevel,
        byte armorKind,
        ClassDef classDef,
        bool fixKnightShield)
    {
        var items = content.Catalog.Tables.Items;
        var minLevels = armorKind switch
        {
            0 => items.ArmorPlateMinLevels,
            1 => items.ArmorChainMinLevels,
            _ => items.ArmorLeatherMinLevels,
        };
        var basePrices = armorKind switch
        {
            0 => items.ArmorPlatePrices,
            1 => items.ArmorChainPrices,
            _ => items.ArmorLeatherPrices,
        };

        for (byte type = 0; type < 11; type++)
        {
            if (shopLevel < minLevels[type])
                continue;

            var item = ItemFactory.CreatePlainArmor(type, armorKind);

            if (!ItemQueryRules.CanClassEquip(item, classDef, fixKnightShield, out _))
                continue;

            uint tmplPrice = basePrices[type];
            item.Value = Math.Max(1u, (tmplPrice * 3u) >> 2);
            var asking = pricing.ApplyHolidayPrice(tmplPrice, ShopRules.BuildingKindStore, 3);
            armorOut.Add(new(item, asking, tmplPrice, false, false, armorKind));
        }
    }

    private void AppendPlainWeapons(
        List<StoreStockEntry> weaponsOut,
        byte shopLevel,
        ClassDef classDef,
        bool fixKnightShield)
    {
        var items = content.Catalog.Tables.Items;

        for (byte type = 0; type < 18; type++)
        {
            if (shopLevel < items.WeaponMinLevels[type])
                continue;

            var item = ItemFactory.CreatePlainWeapon(type);

            if (!ItemQueryRules.CanClassEquip(item, classDef, fixKnightShield, out _))
                continue;

            uint tmplPrice = items.WeaponPrices[type];
            item.Value = Math.Max(1u, (tmplPrice * 3u) >> 2);
            var asking = pricing.ApplyHolidayPrice(tmplPrice, ShopRules.BuildingKindStore, 2);
            weaponsOut.Add(new(item, asking, tmplPrice, true, false, 0));
        }
    }

    private void TryRollShopMagicWeapon(
        List<StoreStockEntry> weaponsOut,
        byte shopLevel,
        List<byte> usedKeys,
        ClassDef classDef,
        bool fixKnightShield)
    {
        var tables = content.Catalog.Tables;
        var minLevels = tables.Items.WeaponMinLevels;

        if (!ShopRules.AnyLevelAllowed(minLevels, 18, shopLevel))
            return;

        for (var retries = 0; retries < ShopRules.MaxMagicStockRetries; retries++)
        {
            var weaponType = (byte)rolls.RollAllowedIndex(minLevels, 18, shopLevel);
            var shopKey = (byte)(10 + weaponType);
            uint tmplPrice = tables.Items.WeaponPrices[weaponType];

            if (!RollMagicQuality(true, shopLevel, ref shopKey, ref tmplPrice, out var material, out var enchant))
                return;

            if (RegisterShopKey(usedKeys, shopKey))
                continue;

            var item = ItemFactory.CreateEnchantedWeapon(weaponType, material, enchant, tables);

            if (ItemQueryRules.CanClassEquip(item, classDef, fixKnightShield, out _))
            {
                var asking = pricing.ApplyHolidayPrice(tmplPrice, ShopRules.BuildingKindStore, 2);
                weaponsOut.Add(new(item, asking, tmplPrice, true, true, 0));
                return;
            }
        }
    }

    private void TryRollShopMagicArmor(
        List<StoreStockEntry> armorOut,
        byte shopLevel,
        List<byte> usedKeys,
        ClassDef classDef,
        bool fixKnightShield)
    {
        var tables = content.Catalog.Tables;
        var minLevels = tables.Items.ArmorMagicMinLevels;

        if (!ShopRules.AnyLevelAllowed(minLevels, 11, shopLevel))
            return;

        for (var retries = 0; retries < ShopRules.MaxMagicStockRetries; retries++)
        {
            var armorType = (byte)rolls.RollAllowedIndex(minLevels, 11, shopLevel);
            var shopKey = (byte)(100 + armorType);
            uint tmplPrice = tables.Items.ArmorPlatePrices[armorType];

            if (!RollMagicQuality(false, shopLevel, ref shopKey, ref tmplPrice, out var material, out var enchant))
                return;

            if (RegisterShopKey(usedKeys, shopKey))
                continue;

            var item = ItemFactory.CreateEnchantedArmor(armorType, material, enchant, tables);

            if (ItemQueryRules.CanClassEquip(item, classDef, fixKnightShield, out _))
            {
                var asking = pricing.ApplyHolidayPrice(tmplPrice, ShopRules.BuildingKindStore, 3);
                armorOut.Add(new(item, asking, tmplPrice, false, true, InventoryItem.ArmorKindPlate));
            }

            return;
        }
    }

    private bool RollMagicQuality(
        bool isWeapon,
        byte shopLevel,
        ref byte shopKey,
        ref uint tmplPrice,
        out byte material,
        out byte enchant)
    {
        material = InventoryItem.EnchantNone;
        enchant = InventoryItem.EnchantNone;

        var val = (byte)rng.Range(1, 11);
        var qSteps = content.Catalog.Tables.Items.QualitySteps;
        var stepCount = 0;

        for (var i = 0; i < 2; i++)
        {
            if (val < qSteps[i])
                break;

            stepCount++;
        }

        if (stepCount == 0)
        {
            material = RollMaterial(ref shopKey, ref tmplPrice);
            return true;
        }

        if (stepCount == 1)
            return TryRollEnchantment(isWeapon, false, shopLevel, ref shopKey, ref tmplPrice, out enchant);

        material = RollMaterial(ref shopKey, ref tmplPrice);
        return TryRollEnchantment(isWeapon, true, shopLevel, ref shopKey, ref tmplPrice, out enchant);
    }

    private byte RollMaterial(ref byte shopKey, ref uint tmplPrice)
    {
        var items = content.Catalog.Tables.Items;
        shopKey = (byte)(shopKey + 10);
        var roll = (byte)rng.Range(1, 100);
        byte material = 0;

        for (var i = 0; i < 7; i++)
        {
            if (roll < items.MaterialSteps[i])
                break;

            material++;
        }

        shopKey = (byte)(shopKey + material);
        uint mul = items.MaterialPrices[material];
        var scaled = (mul * (tmplPrice & 0xFFFFu)) >> 2;
        tmplPrice = scaled == 0u ? 1u : scaled;
        return material;
    }

    private bool TryRollEnchantment(
        bool isWeapon,
        bool keepMaterial,
        byte shopLevel,
        ref byte shopKey,
        ref uint tmplPrice,
        out byte enchant)
    {
        enchant = InventoryItem.EnchantNone;

        if (!keepMaterial)
            shopKey = (byte)(shopKey + 0x14);

        var items = content.Catalog.Tables.Items;
        var minLevels = isWeapon ? items.WeaponEnchantMinLevels : items.ArmorEnchantMinLevels;

        if (!ShopRules.AnyLevelAllowed(minLevels, 14, shopLevel))
            return false;

        enchant = (byte)rolls.RollAllowedIndex(minLevels, 14, shopLevel);
        shopKey = (byte)(shopKey + enchant);
        uint bonusPrice = isWeapon ? items.WeaponEnchantPrices[enchant] : items.ArmorEnchantPrices[enchant];
        tmplPrice += bonusPrice;
        return true;
    }

    private static bool RegisterShopKey(List<byte> keys, byte key)
    {
        if (keys.Contains(key))
            return true;

        keys.Add(key);
        return false;
    }
}
