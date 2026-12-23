namespace ArenaRE;

/// <summary>Resting recovery, passive fatigue drain, drunkenness countdowns, weekly blessing reset, and Knight midnight repair.</summary>
[World]
public class WorldPlayerRest(AppArenaContent content, WorldPlayer player)
{
    /// <summary>Repairs a Knight's carried armor and weapon durability by up to <c>(Level + 1) * 10</c> points at midnight.</summary>
    public int RepairEquippedEquipmentForKnight()
    {
        if (player.Identity.ClassByte != WorldPlayer.ClassByteKnight)
            return 0;

        var repairAmount = (ushort)((player.Identity.Level + 1) * 10);
        var repairedCount = 0;
        var inventory = player.Pack.Inventory;

        for (var i = 0; i < inventory.Length; i++)
        {
            var item = inventory[i];

            if (!item.IsOccupied)
                continue;

            if (item.DosCategory is InventoryItem.DosCategoryAccessory or InventoryItem.DosCategoryStack)
                continue;

            var gap = (ushort)(item.Durability.MaxCondition - item.Durability.Condition);

            if (gap == 0)
                continue;

            var added = Math.Min(gap, repairAmount);
            item.Durability.Condition = (ushort)(item.Durability.Condition + added);
            inventory[i] = item;
            repairedCount++;
        }

        return repairedCount;
    }

    /// <summary>Clears the weekly Temple blessing bonus word on crossing a Tamriel week boundary.</summary>
    public void ResetWeeklyBlessing() => player.Status.BlessingBonus = 0;

    /// <summary>Steps the 4 overlapping byte countdown timers (including drunkenness decay) by 1 minute.</summary>
    public bool StepDrunkenness() => StepDrunkenness(1);

    /// <summary>Steps the 4 overlapping byte countdown timers (including drunkenness decay) by <paramref name="elapsedMinutes"/>.</summary>
    public bool StepDrunkenness(int elapsedMinutes)
    {
        if (elapsedMinutes <= 0)
            return false;

        var timers = player.Hud.CountdownTimers;
        timers[0] = (byte)Math.Clamp(player.Hud.DrinkTimer, 0, byte.MaxValue);
        timers[1] = (byte)Math.Clamp(player.Hud.DrinkCount, 0, byte.MaxValue);
        var anyChanged = false;

        for (var min = 0; min < elapsedMinutes; min++)
        {
            for (var idx = 0; idx < WorldPlayer.CountdownTimerCount; idx++)
            {
                var value = timers[idx];

                if (value == 0)
                    continue;

                var decremented = (byte)(value - 1);
                timers[idx] = decremented;
                anyChanged = true;

                if (decremented == 0 && timers[idx + 1] != 0)
                    timers[idx + 1]--;
            }
        }

        player.Hud.DrinkTimer = timers[0];
        player.Hud.DrinkCount = timers[1];

        if (player.Hud.DrinkTimer == 0
            && player.Hud.DrinkCount == 0
            && !player.Attributes.HasActiveStatusEffectFlag(WorldPlayer.StatusFlagDrunk))
        {
            player.Status.StatusFlags = (ushort)(player.Status.StatusFlags & ~WorldPlayer.StatusFlagDrunk);
        }

        return anyChanged;
    }

    /// <summary>Applies passive fatigue drain (-11 per tick) with no extra ticks and evaluates exhaustion outcomes.</summary>
    public PassiveFatigueResult StepPassiveFatigue(bool isResting, bool enemiesNear, bool inUnsafeWater) =>
        StepPassiveFatigue(isResting, enemiesNear, inUnsafeWater, 0);

    /// <summary>Applies passive fatigue drain (-11 per tick) and evaluates exhaustion warning, collapse, or death.</summary>
    public PassiveFatigueResult StepPassiveFatigue(
        bool isResting,
        bool enemiesNear,
        bool inUnsafeWater,
        int extraTicks)
    {
        if (isResting)
            return new(0, false, ExhaustionOutcome.None);

        var totalTicks = 1 + Math.Max(0, extraTicks);
        var totalDrained = 0;

        for (var tick = 0; tick < totalTicks; tick++)
        {
            var oldFatigue = (ushort)Math.Clamp(player.Vitals.Fatigue, 0, ushort.MaxValue);
            var newFatigue = (ushort)(oldFatigue - WorldPlayer.FatigueMinuteDrain);
            totalDrained += WorldPlayer.FatigueMinuteDrain;

            if ((short)newFatigue < 0)
                return HandleExhaustionCollapse(totalDrained, enemiesNear, inUnsafeWater);

            player.Vitals.SetFatigueRaw(newFatigue);
        }

        var lowThreshold = Math.Max(
            WorldPlayer.FatigueMinuteDrain * 10,
            player.Vitals.Derived.Tiers.MaxFatigue / 10);
        return new(totalDrained, player.Vitals.Fatigue <= lowThreshold, ExhaustionOutcome.None);
    }

    /// <summary>Returns whether Fatigue, HP, and SP (excluding Sorcerer) have reached full rest recovery.</summary>
    public bool IsRestFullyRecovered()
    {
        var fatigueLimit = player.Attributes.ComputeRestFatigueLimit();

        if ((ushort)((ushort)player.Vitals.Fatigue + WorldPlayer.FatigueRestThreshold) < fatigueLimit)
            return false;

        if (player.Vitals.Hp < player.Vitals.MaxHp)
            return false;

        if (player.Identity.CanCastSpells
            && player.Identity.ClassByte != WorldPlayer.ClassByteSorcerer
            && player.Vitals.Sp < player.Vitals.MaxSp)
        {
            return false;
        }

        return true;
    }

    /// <summary>Restores drained attributes toward base values by <c>Endurance / 10</c> per hour and refreshes derived stats.</summary>
    public void ApplyRestAttributes() => ApplyRestAttributes(null);

    /// <summary>Restores drained attributes toward base values by <c>Endurance / 10</c> per hour and refreshes derived stats.</summary>
    public void ApplyRestAttributes(ClassDef? classDef)
    {
        var attrs = player.Attributes.Attrs256;
        var baseAttrs = player.Attributes.BaseAttrs256;
        var step = (byte)(attrs[(int)PlayerAttribute.Endurance] / 10);

        for (var i = 0; i < WorldPlayer.AttributeCount; i++)
        {
            var cur = attrs[i];
            var baseVal = baseAttrs[i];

            if (cur < baseVal)
            {
                var sum = cur + step;
                attrs[i] = sum > 0xFF || sum > baseVal ? baseVal : (byte)sum;
            }
        }

        player.RecomputeDerived(classDef);
    }

    /// <summary>Recovers drained attributes, HP, Fatigue, and SP (Sorcerer = 0 SP) for <paramref name="hours"/> rest hours.</summary>
    public RestHealResult ApplyRestHeal(int hours, byte regenKind, ClassDef? classDef)
    {
        var clockCatalog = content.Catalog.Tables.Domains.WorldDomain.ClockAndPlayer;
        var clampedHours = (ushort)Math.Clamp(hours, 1, ushort.MaxValue);
        ApplyRestAttributes(classDef);

        var prevHp = player.Vitals.Hp;
        var prevSp = player.Vitals.Sp;
        var prevFatigue = player.Vitals.Fatigue;

        var isLowHp = ApplyRestHpGain(clampedHours, regenKind, clockCatalog);

        if (isLowHp)
            player.Hud.HudPortraitDirty = true;

        ApplyRestFatigueAndSp(clampedHours);
        return new(
            player.Vitals.Hp - prevHp,
            player.Vitals.Sp - prevSp,
            player.Vitals.Fatigue - prevFatigue,
            isLowHp);
    }

    private PassiveFatigueResult HandleExhaustionCollapse(int totalDrained, bool enemiesNear, bool inUnsafeWater)
    {
        player.Vitals.SetFatigueRaw(0);

        if (enemiesNear)
        {
            player.Status.StatusFlags |= WorldPlayer.StatusFlagDead;
            player.Vitals.Hp = 0;
            return new(totalDrained, true, ExhaustionOutcome.DiedInCombat);
        }

        if (inUnsafeWater)
        {
            player.Status.StatusFlags |= WorldPlayer.StatusFlagDead;
            player.Vitals.Hp = 0;
            return new(totalDrained, true, ExhaustionOutcome.Drowned);
        }

        return new(totalDrained, true, ExhaustionOutcome.Collapsed);
    }

    private bool ApplyRestHpGain(ushort clampedHours, byte regenKind, ClockAndPlayerCatalog clockCatalog)
    {
        var healerBonus = player.Identity.ClassByte == WorldPlayer.ClassByteHealer
            ? (ushort)WorldPlayer.HealerRestBonus
            : (ushort)0;
        var maxHp = (ushort)Math.Clamp(player.Vitals.MaxHp, 1, ushort.MaxValue);
        var healMod = (ushort)(short)player.Vitals.Derived.Vitals.HealMod;

        var maxHpHoursLo = (ushort)(maxHp * clampedHours);
        var healRate = (ushort)((ushort)(healMod * 5u) + WorldPlayer.RestHpBaseFactor + healerBonus);
        var hpQuotient = ((uint)maxHpHoursLo * healRate) / WorldPlayer.RestDivisor;
        var hpGain = (ushort)Math.Min(hpQuotient, ushort.MaxValue);

        var perHourBonus = player.Identity.ClassByte == WorldPlayer.ClassByteBarbarian && (short)healMod > 0
            ? healMod
            : (ushort)0;
        var kindBonus = regenKind < clockCatalog.RegenKindBonuses.Length
            ? clockCatalog.RegenKindBonuses[regenKind]
            : (sbyte)0;
        perHourBonus = (ushort)(perHourBonus + (ushort)(short)kindBonus);
        hpGain = (ushort)(hpGain + (ushort)(perHourBonus * clampedHours));

        if ((short)hpGain <= 0)
            hpGain = 1;

        var nextHp = (ushort)(hpGain + (ushort)(short)player.Vitals.Hp);

        if ((short)nextHp > (short)maxHp)
            nextHp = maxHp;

        player.Vitals.Hp = (short)nextHp;
        return nextHp <= (ushort)(maxHp / 10);
    }

    private void ApplyRestFatigueAndSp(ushort clampedHours)
    {
        var healMod = (ushort)(short)player.Vitals.Derived.Vitals.HealMod;
        var fatigueLimit = player.Attributes.ComputeRestFatigueLimit();
        var fatQuotient = ((uint)fatigueLimit * clampedHours) / WorldPlayer.RestDivisor;
        var fatRate = (ushort)((ushort)(healMod * 5u) + WorldPlayer.RestFatigueBaseFactor);
        var fatGain = (ushort)((ushort)Math.Min(fatQuotient, ushort.MaxValue) * fatRate);
        var nextFatigue = (ushort)((ushort)player.Vitals.Fatigue + fatGain);

        if (nextFatigue > fatigueLimit)
            nextFatigue = fatigueLimit;

        player.Vitals.SetFatigueRaw(nextFatigue);

        if (player.Identity.CanCastSpells
            && player.Identity.ClassByte != WorldPlayer.ClassByteSorcerer
            && player.Vitals.Sp < player.Vitals.MaxSp)
        {
            var maxSp = (ushort)Math.Clamp(player.Vitals.MaxSp, 0, ushort.MaxValue);
            var spGain = (ushort)((ushort)(maxSp * clampedHours) >> 3);
            var nextSp = (ushort)((ushort)player.Vitals.Sp + spGain);

            if (nextSp > maxSp)
                nextSp = maxSp;

            player.Vitals.Sp = nextSp;
        }
    }
}
