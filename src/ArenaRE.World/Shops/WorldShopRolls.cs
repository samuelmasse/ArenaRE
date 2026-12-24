namespace ArenaRE;

/// <summary>Deterministic classic Arena shop tier, price factor, lockpicking, and potion rolls.</summary>
[World]
public class WorldShopRolls(
    AppArenaContent content,
    ArenaRng rng,
    WorldPlayer player,
    WorldGeography geography)
{
    /// <summary>Resolves the player's <see cref="ClassDef"/> from the loaded catalog.</summary>
    public ClassDef ResolvePlayerClassDef()
    {
        var classes = content.Catalog.Characters.Classes;

        if ((uint)player.Identity.ClassIndex < (uint)classes.Count)
            return classes[player.Identity.ClassIndex];

        return new(
            player.Identity.ClassIndex,
            player.Identity.ClassByte,
            string.Empty,
            8,
            0,
            1000,
            0,
            player.Identity.CanCastSpells,
            false,
            false,
            [],
            []);
    }

    /// <summary>Rolls a shop's inventory and service level from <paramref name="cityType"/>.</summary>
    public byte RollShopLevel(byte cityType)
    {
        var shopTables = content.Catalog.Tables.Shops;
        var steps = shopTables.ShopLevelSteps;
        var roll = (byte)rng.Range(0, 0x65);
        var band = 0;

        for (var i = 0; i < steps.Length; i++)
        {
            band = i;

            if (roll <= steps[i])
                break;
        }

        var ranges = cityType switch
        {
            0 => shopTables.ShopLevelRangesCity0,
            1 => shopTables.ShopLevelRangesCity1,
            _ => shopTables.ShopLevelRangesOther,
        };

        var idx = Math.Min(band * 2, ranges.Length - 2);
        return (byte)rng.Range(ranges[idx], ranges[idx + 1]);
    }

    /// <summary>Rolls merchant quality and price/mood factor bytes for a building type and level.</summary>
    public (byte ShopQuality, byte PriceFactor) RollShopPriceFactors(byte locationType, byte baseLevel)
    {
        var factorLo = 0x32;
        var factorHi = 0x65;
        var qualityLo = 0x28;
        var qualityHi = 0x51;

        if (locationType == ShopRules.BuildingKindTavern)
        {
            factorLo = 1;
            qualityHi = 0x3D;
        }
        else if (locationType == ShopRules.BuildingKindStore)
        {
            factorLo = 1;
            qualityLo = 0x1E;
            qualityHi = 0x47;
        }

        var factorRoll = rng.Range(factorLo, factorHi);
        var qualityRoll = rng.Range(qualityLo, qualityHi);
        return ((byte)(qualityRoll + baseLevel), (byte)(baseLevel + factorRoll));
    }

    /// <summary>Rolls a shop profile using the active RNG stream.</summary>
    public ShopProfile RollShopProfile(byte locationType, byte cityType)
    {
        var level = RollShopLevel(cityType);
        var (quality, priceFactor) = RollShopPriceFactors(locationType, level);
        return new(level, quality, priceFactor);
    }

    /// <summary>Deterministically rolls a shop profile using <paramref name="deterministicSeed"/>.</summary>
    public ShopProfile RollShopProfile(byte locationType, byte cityType, uint deterministicSeed)
    {
        var savedSeed = rng.Seed;
        rng.Seed = deterministicSeed == 0u ? 1u : deterministicSeed;
        var profile = RollShopProfile(locationType, cityType);
        rng.Seed = savedSeed;
        return profile;
    }

    /// <summary>Evaluates a shop lockpicking or stealing skill roll and witness guard check.</summary>
    public ShopLockpickOutcome RollShopLockpick(byte shopLevel, bool alertGuardsOnWitness)
    {
        var outcome = RollShopLockpickOnly(shopLevel);

        if (outcome.Succeeded)
            return outcome;

        var guardsAlerted = RollShopWitnessCheck((byte)outcome.Chance, alertGuardsOnWitness);
        return outcome with { GuardsAlerted = guardsAlerted };
    }

    /// <summary>Evaluates only the shop lockpicking or stealing skill roll without rolling the post-message witness check.</summary>
    public ShopLockpickOutcome RollShopLockpickOnly(byte shopLevel)
    {
        var denom = (ushort)(shopLevel * 100u);

        if (denom == 0)
            return new(false, 0, 100, false);

        var attrSum = (ushort)(
            player.Attributes.Attrs256[(int)PlayerAttribute.Intelligence] +
            player.Attributes.Attrs256[(int)PlayerAttribute.Agility]);
        var scaledStat = (ushort)ArenaRng.Scale256ToPercentSigned((short)attrSum);
        var divisors = content.Catalog.Tables.Items.ClassLockpickDivisors;
        var classDivisor = divisors[Math.Clamp(player.Identity.ClassIndex, 0, divisors.Length - 1)];

        if (classDivisor == 0)
            return new(false, 0, 100, false);

        var classQuot = (ushort)(scaledStat / classDivisor);

        if (classQuot > 0xFF)
            return new(false, 0, 100, false);

        var levelPlusOne = (ushort)(byte)(player.Identity.Level + 1);
        var prod1Lo = (ushort)((byte)classQuot * levelPlusOne);
        var rawChance32 = (uint)prod1Lo * 100u / denom;

        if (rawChance32 > 0xFFFFu)
            return new(false, 0, 100, false);

        var roll = (int)(rng.Next() % 100u);
        var clampedChance = Math.Clamp((int)(short)(ushort)rawChance32, 0, 100);
        return new(roll <= clampedChance, clampedChance, roll, false);
    }

    /// <summary>Evaluates the post-failure shop witness check against <c>100 - effectiveChance</c>.</summary>
    public bool RollShopWitnessCheck(byte effectiveChance, bool alertGuardsOnWitness)
    {
        var guardRoll = (int)(rng.Next() % 100u);
        var guardsAlerted = guardRoll < 100 - effectiveChance;

        if (guardsAlerted && alertGuardsOnWitness)
            geography.Place.IsBrokenIn = true;

        return guardsAlerted;
    }

    /// <summary>Rolls a random index in <c>0..count-1</c> whose minimum level is at most <paramref name="shopLevel"/>.</summary>
    public int RollAllowedIndex(ReadOnlySpan<byte> minTable, int count, byte shopLevel)
    {
        for (var attempt = 0; attempt < 256; attempt++)
        {
            var pick = rng.Range(0, count);

            if (pick >= minTable.Length || shopLevel >= minTable[pick])
                return pick;
        }

        return 0;
    }

    /// <summary>Rolls a random potion item record using the unpacked potion price and spell tables.</summary>
    public InventoryItem RollPotion(bool unidentified)
    {
        var tables = content.Catalog.Tables;
        var potionType = (byte)rng.Range(0, ShopRules.PotionTypeCount);
        var item = ItemFactory.CreatePotion(potionType, 1, unidentified);
        item.Value = tables.Items.PotionPrices[potionType];
        item.Enchant.Payload = tables.Magic.PotionSpellIds[potionType];
        return item;
    }
}
