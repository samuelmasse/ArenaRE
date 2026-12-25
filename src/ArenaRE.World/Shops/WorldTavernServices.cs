namespace ArenaRE;

/// <summary>Tavern room rental, sneaking, drink menu, and intoxication services.</summary>
[World]
public class WorldTavernServices(
    AppArenaContent content,
    ArenaRng rng,
    WorldClock clock,
    WorldPlayer player,
    WorldSessionState sessionState,
    WorldShopPricing pricing,
    WorldShopRolls rolls)
{
    /// <summary>Returns whether today's Tavern holiday grants a free 1-day room.</summary>
    public bool IsFreeRoomHoliday() =>
        content.IsLoaded && pricing.ApplyHolidayPrice(100u, ShopRules.BuildingKindTavern, 3) == 0u;

    /// <summary>Returns all 5 tavern inn room tiers with unpacked names and holiday-scaled nightly prices.</summary>
    public List<TavernRoomOption> GetRoomOptions()
    {
        var shops = content.Catalog.Tables.Shops;
        var freeHoliday = IsFreeRoomHoliday();
        var list = new List<TavernRoomOption>(ShopRules.TavernRoomTierCount);

        for (var i = 0; i < ShopRules.TavernRoomTierCount; i++)
        {
            var name = shops.InnRoomNames[i];
            var basePrice = shops.InnRoomPrices[i];
            var scaled = freeHoliday ? 0u : pricing.ApplyHolidayPrice(basePrice, ShopRules.BuildingKindTavern, 3);
            list.Add(new(i, name, basePrice, scaled, freeHoliday));
        }

        return list;
    }

    /// <summary>Computes the starting room rental price for <paramref name="days"/> nights of <paramref name="roomTier"/>.</summary>
    public uint ComputeRoomTotalPrice(int roomTier, byte days)
    {
        var tier = Math.Clamp(roomTier, 0, ShopRules.TavernRoomTierCount - 1);
        var baseNightly = (byte)content.Catalog.Tables.Shops.InnRoomPrices[tier];
        var rawTotal = (ushort)(baseNightly * days);
        return pricing.ApplyHolidayPrice(rawTotal, ShopRules.BuildingKindTavern, 3);
    }

    /// <summary>Finalizes renting a tavern room for <paramref name="days"/> nights at <paramref name="agreedPrice"/>.</summary>
    public bool TryRentRoom(
        uint locationKey,
        int buildingIndex,
        int roomTier,
        byte days,
        uint agreedPrice,
        out RoomRentalResult result)
    {
        var clampedDays = Math.Max((byte)1, days);
        var clampedTier = Math.Clamp(roomTier, 0, ShopRules.TavernRoomTierCount - 1);

        if (player.Status.Gold < agreedPrice)
        {
            result = new(false, "Not enough gold to rent room.", default, 0u);
            return false;
        }

        player.Status.Gold -= agreedPrice;
        var expiresAt = clock.TotalMinutes + (uint)clampedDays * WorldClock.MinutesPerDay;
        var rec = new RentedRoomRecord(locationKey, buildingIndex, clampedTier, expiresAt);
        UpsertRentedRoom(rec, (ushort)(clampedDays * 24u));
        sessionState.Carryover.RestRegenKind = (byte)clampedTier;

        result = new(true, string.Empty, rec, agreedPrice);
        return true;
    }

    /// <summary>Attempts to sneak into an unoccupied tavern room using classic rules.</summary>
    public bool TrySneakIntoRoom(uint locationKey, int buildingIndex, byte shopLevel, out RoomSneakResult result) =>
        TrySneakIntoRoom(locationKey, buildingIndex, shopLevel, false, out result);

    /// <summary>Attempts to sneak into an unoccupied tavern room.</summary>
    public bool TrySneakIntoRoom(
        uint locationKey,
        int buildingIndex,
        byte shopLevel,
        bool fixSneakHours,
        out RoomSneakResult result) =>
        TrySneakIntoRoomCore(locationKey, buildingIndex, shopLevel, fixSneakHours, deferWitnessRoll: false, out result);

    /// <summary>
    /// Attempts to sneak into an unoccupied tavern room without rolling the post-message witness check on failure.
    /// </summary>
    public bool TrySneakIntoRoomDeferredWitness(
        uint locationKey,
        int buildingIndex,
        byte shopLevel,
        bool fixSneakHours,
        out RoomSneakResult result) =>
        TrySneakIntoRoomCore(locationKey, buildingIndex, shopLevel, fixSneakHours, deferWitnessRoll: true, out result);

    private bool TrySneakIntoRoomCore(
        uint locationKey,
        int buildingIndex,
        byte shopLevel,
        bool fixSneakHours,
        bool deferWitnessRoll,
        out RoomSneakResult result)
    {
        var lockpick = deferWitnessRoll
            ? rolls.RollShopLockpickOnly(shopLevel)
            : rolls.RollShopLockpick(shopLevel, true);

        if (!lockpick.Succeeded)
        {
            result = new(false, lockpick, null, -1);
            return false;
        }

        var roomTier = rng.Range(0, ShopRules.TavernRoomTierCount);
        var expiresAt = clock.TotalMinutes + WorldClock.MinutesPerDay;
        var hoursLeft = fixSneakHours ? (ushort)24 : (ushort)expiresAt;
        var rec = new RentedRoomRecord(locationKey, buildingIndex, roomTier, expiresAt);
        UpsertRentedRoom(rec, hoursLeft);
        sessionState.Carryover.RestRegenKind = (byte)roomTier;

        result = new(true, lockpick, rec, roomTier);
        return true;
    }

    /// <summary>Unpacks all 16 tavern drinks with holiday-scaled prices.</summary>
    public List<TavernDrinkOption> GetAllDrinks()
    {
        var shops = content.Catalog.Tables.Domains.WorldDomain.Shops;
        var list = new List<TavernDrinkOption>(ShopRules.TavernDrinkPoolCount);

        for (byte idx = 0; idx < ShopRules.TavernDrinkPoolCount; idx++)
        {
            var basePrice = shops.DrinkPrices[idx];
            var price = pricing.ApplyHolidayPrice(basePrice, ShopRules.BuildingKindTavern, 2);
            list.Add(new(idx, shops.DrinkNames[idx], basePrice, price));
        }

        return list;
    }

    /// <summary>Deterministically rolls a tavern's 10-drink menu seeded by <paramref name="tavernSeed"/>.</summary>
    public List<TavernDrinkOption> GetDrinkOptions(uint tavernSeed)
    {
        var allDrinks = GetAllDrinks();
        var savedSeed = rng.Seed;
        rng.Seed = tavernSeed == 0u ? 1u : tavernSeed;
        var menu = RollDrinkMenu(allDrinks);
        rng.Seed = savedSeed;
        return menu;
    }

    /// <summary>Buys and serves a tavern drink, applying intoxication when tolerance is exceeded.</summary>
    public bool TryBuyDrink(
        IReadOnlyList<TavernDrinkOption> menu,
        int menuPickIndex,
        out DrinkPurchaseResult result)
    {
        if ((uint)menuPickIndex >= (uint)menu.Count)
        {
            result = new(false, "Invalid drink selection.", 0u, player.Hud.DrinkCount, false);
            return false;
        }

        var drink = menu[menuPickIndex];

        if (player.Status.Gold < drink.Price)
        {
            result = new(false, "Not enough gold for drink.", 0u, player.Hud.DrinkCount, false);
            return false;
        }

        player.Status.Gold -= drink.Price;
        player.Hud.DrinkTimer = ShopRules.DrinkTimerTicks;
        player.Hud.DrinkCount = (byte)(player.Hud.DrinkCount + 1);

        var divisor = player.Identity.RaceIndex != 0 ? 25 : 12;
        var tolerance = (byte)(player.Attributes.Attrs256[(int)PlayerAttribute.Endurance] / divisor);
        var becameDrunk = false;

        if (tolerance < player.Hud.DrinkCount)
        {
            var strengthPrice = tolerance < menu.Count ? menu[tolerance].BasePrice : drink.BasePrice;
            becameDrunk = ApplyDrunkEffect(strengthPrice);
        }

        result = new(true, string.Empty, drink.Price, player.Hud.DrinkCount, becameDrunk);
        return true;
    }

    private List<TavernDrinkOption> RollDrinkMenu(List<TavernDrinkOption> allDrinks)
    {
        Span<byte> taken = stackalloc byte[ShopRules.TavernDrinkMenuCount];
        var menu = new List<TavernDrinkOption>(ShopRules.TavernDrinkMenuCount);

        for (var slot = 0; slot < ShopRules.TavernDrinkMenuCount; slot++)
        {
            byte drinkKind = 0;

            for (var attempt = 0; attempt < 256; attempt++)
            {
                drinkKind = (byte)rng.Range(0, ShopRules.TavernDrinkPoolCount);

                if (!ShopRules.IsDrinkTaken(taken, drinkKind))
                    break;
            }

            menu.Add(allDrinks[drinkKind]);
        }

        return menu;
    }

    private void UpsertRentedRoom(RentedRoomRecord rec, ushort hoursLeft)
    {
        var rooms = player.Pack.RentedRooms;
        var updated = false;

        for (var i = 0; i < rooms.Count; i++)
        {
            if (rooms[i].LocationKey == rec.LocationKey)
            {
                rooms[i] = rec;
                updated = true;
                break;
            }
        }

        if (!updated)
            rooms.Add(rec);

        sessionState.Archive.WorkingFiles[$"IN{rec.LocationKey}"] = DosCompanionCodec.WriteTavernRoom(
            new(hoursLeft, rec.ExpiresAtMinute));
    }

    /// <summary>Formats the classic bottom-viewport effect banner displayed when alcohol causes intoxication.</summary>
    public string FormatDrunkEffectMessage()
    {
        if (content.IsLoaded)
        {
            var magic = content.Catalog.Tables.Magic;

            if (magic.EffectMessageNames.Length > 5 && !string.IsNullOrEmpty(magic.EffectYouAreFormat))
                return magic.EffectYouAreFormat.Replace("%s", magic.EffectMessageNames[5], StringComparison.Ordinal);
        }

        return "You are drunk.";
    }

    private bool ApplyDrunkEffect(ushort drinkBasePrice)
    {
        var slot = AllocateFreeEffectSlot();

        if (slot == null)
            return false;

        var wasFree = !slot.Identity.IsActive || slot.Identity.Phase == ActiveEffectSlot.FreeSentinel;
        var drunkFactors = content.Catalog.Tables.Domains.WorldDomain.Shops.DrunkFactors;
        var period = player.Identity.RaceIndex != 0 ? 60 : 120;
        player.SpellTimers.EffectCounts[5] = (byte)(player.SpellTimers.EffectCounts[5] + 1);

        if (wasFree)
            slot.Clear();

        slot.Identity.IsActive = true;
        slot.Identity.Flags = WorldPlayer.StatusFlagDrunk;
        slot.Identity.EffectKind = 5;
        slot.Identity.Phase = 0;
        slot.Timing.TimerMinutes = 1;
        slot.Timing.PeriodMinutes = period;
        slot.Timing.RemainingTicks = period;
        slot.Timing.DurationMinutes = period;
        slot.Timing.PhaseBTimerMinutes = 1;
        slot.Timing.PhaseBPeriodMinutes = period;
        slot.Timing.PhaseBModeOrLeft = ActiveEffectSlot.PhaseBForever;
        slot.Target = new(ActiveEffectSlot.PlayerTargetOffset, ActiveEffectSlot.PlayerTargetSegment);
        player.Attributes.Attrs256.CopyTo(slot.Snapshot.BaseAttrSnapshots);
        slot.Snapshot.Hp = (ushort)Math.Clamp(player.Vitals.Hp, 0, ushort.MaxValue);
        slot.Snapshot.Sp = (ushort)Math.Clamp(player.Vitals.Sp, 0, ushort.MaxValue);
        slot.Snapshot.Fatigue = (ushort)Math.Clamp(player.Vitals.Fatigue, 0, ushort.MaxValue);

        var negPrice = (ushort)(0u - drinkBasePrice);

        for (var attr = 0; attr < WorldPlayer.AttributeCount; attr++)
        {
            var factor = drunkFactors[attr];
            slot.PhaseA.AttrDeltas[attr] = (sbyte)(byte)(drinkBasePrice * factor);
            slot.PhaseB.AttrDeltas[attr] = (sbyte)(byte)(negPrice * factor);
        }

        player.Status.StatusFlags |= WorldPlayer.StatusFlagDrunk;
        player.RecomputeDerivedStats();
        return true;
    }

    private ActiveEffectSlot? AllocateFreeEffectSlot()
    {
        var effects = player.Attributes.ActiveEffects;

        if (effects.Length == 0)
            return null;

        for (var i = 0; i < effects.Length; i++)
        {
            if (!effects[i].Identity.IsActive || effects[i].Identity.Phase == ActiveEffectSlot.FreeSentinel)
                return effects[i];
        }

        return effects[^1];
    }
}
