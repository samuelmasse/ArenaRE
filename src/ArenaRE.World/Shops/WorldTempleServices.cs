namespace ArenaRE;

/// <summary>Temple healing, affliction curing, and weekly blessing donation services.</summary>
[World]
public class WorldTempleServices(
    AppArenaContent content,
    WorldClock clock,
    WorldPlayer player,
    WorldShopPricing pricing)
{
    private uint lastDonationMinute;
    private ushort lastDonationAmount;

    /// <summary>Computes Temple HP healing cost for the player's current level.</summary>
    public uint ComputeHealCost()
    {
        var levelPlusOne = (byte)(player.Identity.Level + 1);
        var baseCost = (ushort)(ShopRules.TempleHealRatePerLevel * levelPlusOne);
        return pricing.ApplyHolidayPrice(baseCost, ShopRules.BuildingKindTemple, 2);
    }

    /// <summary>Heals the player to full HP at a Temple, refusing when already at full health.</summary>
    public bool TryHealAtTemple(out TempleHealResult result) => TryHealAtTemple(false, out result);

    /// <summary>Charges Temple healing and optionally defers restoring HP until the temple message is dismissed.</summary>
    public bool TryHealAtTemple(bool deferHpRestore, out TempleHealResult result)
    {
        if (player.Vitals.Hp >= player.Vitals.MaxHp)
        {
            result = new(false, true, 0u, 0, "You are already at full health.");
            return false;
        }

        var cost = ComputeHealCost();

        if (player.Status.Gold < cost)
        {
            result = new(false, false, 0u, 0, "Not enough gold for healing.");
            return false;
        }

        var restored = player.Vitals.MaxHp - player.Vitals.Hp;
        player.Status.Gold -= cost;

        if (!deferHpRestore)
            player.Vitals.Hp = player.Vitals.MaxHp;

        result = new(true, false, cost, restored, string.Empty);
        return true;
    }

    /// <summary>Computes the Temple cure cost for affliction index <paramref name="cureIndex"/>.</summary>
    public uint ComputeCureDiseaseCost(int cureIndex)
    {
        var baseCost = ComputeCureBaseCost(cureIndex);
        return pricing.ApplyHolidayPrice(baseCost, ShopRules.BuildingKindTemple, 3);
    }

    /// <summary>Lists active curable afflictions on the player, adding Cure All when multiple are active.</summary>
    public List<TempleAfflictionOption> GetAfflictionOptions()
    {
        var cureNames = content.Catalog.Tables.Domains.WorldDomain.Shops.CureNames;
        var options = new List<TempleAfflictionOption>(5);
        ushort preHolidaySum = 0;

        if ((player.Status.StatusFlags & WorldPlayer.StatusFlagDiseased) != 0 || player.Status.ActiveDiseaseId >= 0)
            AddCureOption(options, TempleAfflictionKind.Disease, cureNames[0], 0, ref preHolidaySum);

        if ((player.Status.StatusFlags & WorldPlayer.StatusFlagPoisoned) != 0)
            AddCureOption(options, TempleAfflictionKind.Poison, cureNames[1], 1, ref preHolidaySum);

        if ((player.Status.StatusFlags & WorldPlayer.StatusFlagCursed) != 0)
            AddCureOption(options, TempleAfflictionKind.Curse, cureNames[2], 2, ref preHolidaySum);

        if (HasDrainedAttributes())
            AddCureOption(options, TempleAfflictionKind.DrainedAttributes, "Restore Attributes", 2, ref preHolidaySum);

        if (options.Count > 1)
        {
            var allScaled = pricing.ApplyHolidayPrice(preHolidaySum, ShopRules.BuildingKindTemple, 3);
            options.Add(new(TempleAfflictionKind.All, "Cure all", preHolidaySum, allScaled));
        }

        return options;
    }

    /// <summary>Applies a Temple cure for <paramref name="affliction"/>, refusing when the player is healthy.</summary>
    public bool TryApplyTempleCure(TempleAfflictionKind affliction, out TempleCureResult result)
    {
        var options = GetAfflictionOptions();

        if (options.Count == 0)
        {
            result = new(false, true, 0u, 0, "You are not afflicted.");
            return false;
        }

        var matchIdx = FindCureOption(options, affliction);

        if (matchIdx < 0)
        {
            result = new(false, true, 0u, 0, "Selected affliction is not active.");
            return false;
        }

        var opt = options[matchIdx];

        if (player.Status.Gold < opt.Cost)
        {
            result = new(false, false, 0u, 0, "Not enough gold for cure.");
            return false;
        }

        player.Status.Gold -= opt.Cost;
        ushort cleared = 0;

        if (affliction == TempleAfflictionKind.All)
        {
            for (var i = 0; i < options.Count; i++)
            {
                if (options[i].Kind != TempleAfflictionKind.All)
                    cleared |= ClearSingleAffliction(options[i].Kind);
            }
        }
        else
        {
            cleared = ClearSingleAffliction(affliction);
        }

        result = new(true, false, opt.Cost, cleared, string.Empty);
        return true;
    }

    /// <summary>Computes the minimum Temple Blessing donation for the player's current level.</summary>
    public uint ComputeBlessingCost()
    {
        var levelPlusOne = (byte)(player.Identity.Level + 1);
        var baseMin = (ushort)(levelPlusOne * ShopRules.TempleBlessRatePerLevel);
        return pricing.ApplyHolidayPrice(baseMin, ShopRules.BuildingKindTemple, 5);
    }

    /// <summary>Processes a Temple blessing donation using classic same-day rules.</summary>
    public bool TryBuyTempleBlessing(ushort donationGold, out TempleBlessingResult result) =>
        TryBuyTempleBlessing(donationGold, false, out result);

    /// <summary>Processes a Temple blessing donation, adding scaled combat bonus to BlessingBonus.</summary>
    public bool TryBuyTempleBlessing(ushort donationGold, bool fixSecondDonation, out TempleBlessingResult result)
    {
        var minDonation = (ushort)(ComputeBlessingCost() & 0xFFFFu);

        if (donationGold == 0)
        {
            result = new(false, false, 0u, minDonation, 0, (ushort)player.Status.BlessingBonus, "Donation must be greater than zero.");
            return false;
        }

        if (donationGold < minDonation)
        {
            result = new(false, false, 0u, minDonation, 0, (ushort)player.Status.BlessingBonus, "Donation is below the temple minimum.");
            return false;
        }

        if (player.Status.Gold < donationGold)
        {
            result = new(false, false, 0u, minDonation, 0, (ushort)player.Status.BlessingBonus, "Not enough gold for donation.");
            return false;
        }

        player.Status.Gold -= donationGold;
        var grantBlessing = EvaluateBlessingEligibility(donationGold, minDonation, fixSecondDonation, out var effectiveDonation);
        ushort bonusAdded = 0;

        if (grantBlessing && minDonation > 0)
        {
            var percentGain = (ushort)(effectiveDonation / minDonation);
            bonusAdded = (ushort)ArenaRng.ScalePercentTo256Signed((short)percentGain);
            player.Status.BlessingBonus = (ushort)(player.Status.BlessingBonus + bonusAdded);
        }

        result = new(true, grantBlessing, donationGold, minDonation, bonusAdded, (ushort)player.Status.BlessingBonus, string.Empty);
        return true;
    }

    private void AddCureOption(
        List<TempleAfflictionOption> options,
        TempleAfflictionKind kind,
        string name,
        int cureIndex,
        ref ushort preHolidaySum)
    {
        var baseCost = ComputeCureBaseCost(cureIndex);
        var scaled = pricing.ApplyHolidayPrice(baseCost, ShopRules.BuildingKindTemple, 3);
        preHolidaySum = (ushort)(preHolidaySum + baseCost);
        options.Add(new(kind, name, baseCost, scaled));
    }

    private bool EvaluateBlessingEligibility(
        ushort donationGold,
        ushort minDonation,
        bool fixSecondDonation,
        out ushort effectiveDonation)
    {
        var previousDonation = lastDonationAmount;
        lastDonationAmount = donationGold;
        effectiveDonation = donationGold;
        var now = clock.TotalMinutes;

        if (lastDonationMinute == 0u)
        {
            lastDonationMinute = now;
            return true;
        }

        if (now - lastDonationMinute > WorldClock.MinutesPerDay)
        {
            lastDonationMinute = 0u;
            return true;
        }

        if (fixSecondDonation && donationGold > previousDonation)
        {
            var excess = (ushort)(donationGold - previousDonation);

            if (excess >= minDonation)
            {
                effectiveDonation = excess;
                return true;
            }
        }

        return false;
    }

    private ushort ComputeCureBaseCost(int cureIndex)
    {
        var idx = Math.Clamp(cureIndex, 0, 2);
        var factor = content.Catalog.Tables.Domains.WorldDomain.Shops.CurePriceFactors[idx];
        var clampedLevel = (byte)(player.Identity.Level + 1);

        if (clampedLevel > ShopRules.TempleCureMaxLevel)
            clampedLevel = ShopRules.TempleCureMaxLevel;

        return (ushort)(factor * clampedLevel + (ushort)Math.Clamp(player.Vitals.MaxHp, 0, ushort.MaxValue));
    }

    private bool HasDrainedAttributes()
    {
        if ((player.Status.StatusFlags & WorldPlayer.StatusFlagDrained) != 0)
            return true;

        var effects = player.Attributes.ActiveEffects;

        for (var i = 0; i < effects.Length; i++)
        {
            if (effects[i].Identity.IsActive && effects[i].Identity.EffectKind == ActiveEffectSlot.DrainKind)
                return true;
        }

        return false;
    }

    private ushort ClearSingleAffliction(TempleAfflictionKind kind) => kind switch
    {
        TempleAfflictionKind.Disease => ClearDisease(),
        TempleAfflictionKind.Poison => ClearFlagEffects(WorldPlayer.StatusFlagPoisoned),
        TempleAfflictionKind.Curse => ClearFlagEffects(WorldPlayer.StatusFlagCursed),
        TempleAfflictionKind.DrainedAttributes => ClearDrainedAttributes(),
        _ => 0,
    };

    private ushort ClearDisease()
    {
        player.Status.StatusFlags = (ushort)(player.Status.StatusFlags & ~WorldPlayer.StatusFlagDiseased);
        player.Status.ActiveDiseaseId = -1;
        var effects = player.Attributes.ActiveEffects;

        for (var i = 0; i < effects.Length; i++)
        {
            if (effects[i].Identity.IsActive
                && (effects[i].Identity.EffectKind >= ActiveEffectSlot.FirstDiseaseKind
                    || (effects[i].Identity.Flags & WorldPlayer.StatusFlagDiseased) != 0))
                effects[i].Clear();
        }

        return WorldPlayer.StatusFlagDiseased;
    }

    private ushort ClearFlagEffects(ushort flag)
    {
        player.Status.StatusFlags = (ushort)(player.Status.StatusFlags & ~flag);
        var effects = player.Attributes.ActiveEffects;

        for (var i = 0; i < effects.Length; i++)
        {
            if (effects[i].Identity.IsActive && (effects[i].Identity.Flags & flag) != 0)
                effects[i].Clear();
        }

        return flag;
    }

    private ushort ClearDrainedAttributes()
    {
        player.Status.StatusFlags = (ushort)(player.Status.StatusFlags & ~WorldPlayer.StatusFlagDrained);
        var effects = player.Attributes.ActiveEffects;

        for (var i = 0; i < effects.Length; i++)
        {
            var slot = effects[i];

            if (!slot.Identity.IsActive || slot.Identity.EffectKind != ActiveEffectSlot.DrainKind)
                continue;

            for (var a = 0; a < WorldPlayer.AttributeCount; a++)
            {
                if (slot.Snapshot.BaseAttrSnapshots[a] > player.Attributes.Attrs256[a])
                    player.Attributes.Attrs256[a] = slot.Snapshot.BaseAttrSnapshots[a];
            }

            slot.Clear();
        }

        player.RecomputeDerivedStats();
        return WorldPlayer.StatusFlagDrained;
    }

    private static int FindCureOption(List<TempleAfflictionOption> options, TempleAfflictionKind affliction)
    {
        for (var i = 0; i < options.Count; i++)
        {
            if (options[i].Kind == affliction)
                return i;
        }

        return -1;
    }
}
