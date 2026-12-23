namespace ArenaRE;

/// <summary>Generates Mages Guild potion, standard spell, and magic accessory catalogs.</summary>
[World]
public class WorldGuildStock(
    AppArenaContent content,
    ArenaRng rng,
    WorldPlayer player,
    WorldSessionState sessionState,
    WorldShopPricing pricing,
    WorldShopRolls rolls)
{
    /// <summary>Returns all 15 Mages Guild potions with unpacked names and holiday-scaled unit prices.</summary>
    public List<GuildPotionOption> GetPotionOptions()
    {
        var tables = content.Catalog.Tables;
        var list = new List<GuildPotionOption>(ShopRules.PotionTypeCount);

        for (byte idx = 0; idx < ShopRules.PotionTypeCount; idx++)
        {
            var name = tables.Items.PotionNames[idx];
            var basePrice = tables.Items.PotionPrices[idx];
            var spellId = tables.Magic.PotionSpellIds[idx];
            var unitPrice = pricing.ApplyHolidayPrice(basePrice, ShopRules.BuildingKindMagesGuild, 5);
            list.Add(new(idx, name, basePrice, unitPrice, spellId));
        }

        return list;
    }

    /// <summary>Lists all standard spells purchasable in a Mages Guild of level <paramref name="shopLevel"/>.</summary>
    public List<GuildSpellOption> GetPurchasableStandardSpells(byte shopLevel)
    {
        var priceLimit = (ushort)(shopLevel * ShopRules.GuildSpellPricePerLevel);
        var list = new List<GuildSpellOption>();
        var spells = sessionState.Archive.StandardSpells;
        var limit = Math.Min(spells.Count, ShopRules.MaxPurchasableGuildSpellId + 1);

        for (var i = 0; i < limit; i++)
        {
            var spell = spells[i];

            if (!spell.IsDefined)
                continue;

            var basePrice = (ushort)(spell.Cost << 1);

            if (basePrice > priceLimit)
                continue;

            var price = pricing.ApplyHolidayPrice(basePrice, ShopRules.BuildingKindMagesGuild, 2);
            var alreadyKnown = player.Pack.KnownSpellIds.Contains(i);
            list.Add(new(i, spell, basePrice, price, alreadyKnown));
        }

        ShopRules.SortGuildSpells(list);
        return list;
    }

    /// <summary>Deterministically generates Mages Guild magic accessory stock for <paramref name="locationId"/>.</summary>
    public GuildStockCatalog GenerateGuildStock(uint locationId, byte cityType)
    {
        var savedSeed = rng.Seed;
        var guildSeed = locationId + 1000u;
        rng.Seed = guildSeed == 0u ? 1u : guildSeed;
        var catalog = GenerateGuildStockCore(cityType);
        rng.Seed = savedSeed;
        return catalog;
    }

    private GuildStockCatalog GenerateGuildStockCore(byte cityType)
    {
        var profile = rolls.RollShopProfile(ShopRules.BuildingKindMagesGuild, cityType);
        var items = new List<GuildMagicStockEntry>();

        if (profile.ShopLevel < ShopRules.MinGuildStockLevel)
            return new(profile, items);

        var usedKeys = new List<ushort>(ShopRules.MaxMagicStockRetries);
        var remaining = (int)profile.ShopLevel;
        var retries = 0;

        while (remaining > 0)
        {
            var kind = rng.Range(0, 3);
            var made = TryRollMagicItemByKind(kind, profile.ShopLevel, out var item, out var templatePrice, out var key);

            if (made && !usedKeys.Contains(key))
            {
                usedKeys.Add(key);
                var asking = pricing.ApplyHolidayPrice(templatePrice, ShopRules.BuildingKindMagesGuild, 4);
                items.Add(new(item, asking, templatePrice, (byte)kind, key));
            }
            else
            {
                retries++;
                remaining++;

                if (retries >= ShopRules.MaxMagicStockRetries)
                    break;
            }

            remaining--;
        }

        SortGuildStock(items);
        return new(profile, items);
    }

    private static void SortGuildStock(List<GuildMagicStockEntry> items)
    {
        for (var i = 0; i < items.Count - 1; i++)
        {
            for (var j = i + 1; j < items.Count; j++)
            {
                if (items[j].BaseTemplatePrice < items[i].BaseTemplatePrice)
                    (items[i], items[j]) = (items[j], items[i]);
            }
        }
    }

    private bool TryRollMagicItemByKind(
        int kind,
        byte shopLevel,
        out InventoryItem item,
        out uint templatePrice,
        out ushort key) => kind switch
    {
        0 => TryRollMagicKind0(shopLevel, out item, out templatePrice, out key),
        1 => TryRollMagicKind1(shopLevel, out item, out templatePrice, out key),
        _ => TryRollMagicKind2(out item, out templatePrice, out key),
    };

    private bool TryRollMagicKind0(byte shopLevel, out InventoryItem item, out uint templatePrice, out ushort key)
    {
        item = default;
        templatePrice = 0;
        var tables = content.Catalog.Tables;
        var sh = tables.Shops;
        var subKind = (byte)ShopRules.FindThresholdIndex(sh.TrinketSubKindSteps, (byte)(rng.Next() % 100u));
        var variant = (byte)rng.RollExclusive(3);
        var (minTable, typeCount, keyDelta, addTypeToKey) = ResolveKind0Variant(sh, variant);
        key = (ushort)(10 + subKind + keyDelta);

        if (!ShopRules.AnyLevelAllowed(minTable, typeCount, shopLevel))
            return false;

        var spellIdx = (byte)rolls.RollAllowedIndex(minTable, typeCount, shopLevel);

        if (addTypeToKey)
            key = (ushort)(key + spellIdx);

        var charges = (byte)rng.Range(sh.TrinketValueRanges[subKind * 2], sh.TrinketValueRanges[subKind * 2 + 1]);
        var basePrice = sh.TrinketBasePrices[subKind];
        var perUnit = variant switch
        {
            0 => sh.TrinketVar0UnitPrices[spellIdx],
            1 => sh.TrinketVar1UnitPrices[spellIdx],
            _ => sh.TrinketVar2UnitPrices[spellIdx],
        };

        templatePrice = (uint)basePrice + (ushort)(charges * perUnit);
        item = ItemMagicFactory.CreateMagicTrinketKind0(subKind, variant, spellIdx, charges, tables);
        return true;
    }

    private static (byte[] MinTable, int TypeCount, ushort KeyDelta, bool AddTypeToKey) ResolveKind0Variant(
        ShopTables sh,
        byte variant) => variant switch
    {
        0 => (sh.TrinketVar0MinLevels, 15, 5, true),
        1 => (sh.TrinketVar1MinLevels, 9, 10, true),
        _ => (sh.TrinketVar2MinLevels, 8, 15, false),
    };

    private bool TryRollMagicKind1(byte shopLevel, out InventoryItem item, out uint templatePrice, out ushort key)
    {
        item = default;
        templatePrice = 0;
        key = 0;

        if (shopLevel < ShopRules.MinGuildKind1Level)
            return false;

        var tables = content.Catalog.Tables;
        var sh = tables.Shops;
        var subKind = (byte)ShopRules.FindThresholdIndex(sh.Kind1SubKindSteps, (byte)(rng.Next() % 100u));
        key = (ushort)(100 + subKind);

        if (!ShopRules.AnyLevelAllowed(sh.Kind1MinLevels, 8, shopLevel))
            return false;

        var typeIdx = (byte)rolls.RollAllowedIndex(sh.Kind1MinLevels, 8, shopLevel);
        key = (ushort)(key + typeIdx);
        templatePrice = (uint)sh.Kind1TypePrices[typeIdx] + sh.Kind1SubKindPrices[subKind];
        item = ItemMagicFactory.CreateMagicAccessoryKind1(subKind, typeIdx, tables);
        return true;
    }

    private bool TryRollMagicKind2(out InventoryItem item, out uint templatePrice, out ushort key)
    {
        var tables = content.Catalog.Tables;
        var sh = tables.Shops;
        var subKind = (byte)rng.Range(0, 4);
        var grade = (byte)ShopRules.FindThresholdIndex(sh.Kind2GradeSteps, (byte)rng.Range(0x4C, 0x64));
        key = (ushort)(1000 + subKind + grade);
        templatePrice = (ushort)(sh.Kind2GradePrices[grade] * 50u);
        item = ItemMagicFactory.CreateMagicArmorAccessoryKind2(subKind, grade, tables);
        return true;
    }
}
