namespace ArenaRE;

/// <summary>Pure world clock constants, octagonal distance, elemental resistance, encounter odds, and rest formatting rules.</summary>
public static class LevelClockRules
{
    /// <summary>Maximum approximate world-unit range for creature aura burn (200).</summary>
    public const int AuraMaxRange = 0x00C8;
    /// <summary>Base Magic damage dealt per minute by aura creatures (3).</summary>
    public const short AuraBaseDamage = 3;
    /// <summary>Marker byte identifying aura creatures in the combat catalog (0xFE).</summary>
    public const byte AuraCreatureMarker = 0xFE;
    /// <summary>Willpower divisor for flat elemental damage reduction (26).</summary>
    public const int WillpowerDivisor = 26;
    /// <summary>Number of elemental resistance channels (5).</summary>
    public const int ElementCount = 5;
    /// <summary>Per-tick breath and drowning HP drain step underwater (3).</summary>
    public const int DrownDrainStep = 3;
    /// <summary>Maximum nested exhaustion collapse recursion depth (200).</summary>
    public const int MaxExhaustionDepth = 200;
    /// <summary>Maximum valid encounter table row index (12).</summary>
    public const int MaxEncounterRow = 12;
    /// <summary>Minutes per field-camp visual rest slice (20).</summary>
    public const uint MinutesPerCampSlice = 20u;
    /// <summary>Number of 20-minute slices per camp rest hour (3).</summary>
    public const int CampSlicesPerHour = 3;
    /// <summary>Opening Ria Silmane level-2 vision TEMPLATE.DAT text ID (0x05DC).</summary>
    public const int DreamFirstTextIdValue = 0x05DC;
    /// <summary>Base Ria Silmane Staff of Chaos vision TEMPLATE.DAT text ID (0x050E).</summary>
    public const int DreamBaseTextIdValue = 0x050E;
    /// <summary>Base quest ambush text ID (0x0506).</summary>
    public const int AmbushTextBase = 0x0506;
    /// <summary>Quest ambush level cap (20).</summary>
    public const int AmbushMaxLevel = 20;
    /// <summary>Minimum minutes between quest ambush checks (10).</summary>
    public const int AmbushCountdownMin = 10;
    /// <summary>Exclusive maximum minutes between quest ambush checks (30).</summary>
    public const int AmbushCountdownMaxExclusive = 30;
    /// <summary>Maximum simulation horizon in hours for computing full-recovery duration.</summary>
    public const int MaxSimulatedRecoveryHours = 240;
    /// <summary>Pending level-up check flag bit.</summary>
    public const ushort PendingFlagLevelCheck = 0b0000_0001_0000_0000;
    /// <summary>Pending quest cutscene flag bit suppressing encounters.</summary>
    public const ushort PendingFlagQuestScene = 0b0000_0010_0000_0000;
    /// <summary>Game flag bit pausing clock fatigue, drowning, and encounter events.</summary>
    public const ushort GameFlagPauseClockEvents = 0b0000_0000_0010_0000;
    /// <summary>Game flag bit cleared when an encounter triggers.</summary>
    public const ushort GameFlagClearOnEncounter = 0b0001_0000_0000_0000;
    /// <summary>Game flag bit arming Main Quest Jagar Tharn encounter escalation.</summary>
    public const ushort GameFlagMainQuestEncounter = 0b1000_0000_0000_0000;
    /// <summary>UI flag bit marking today's Tamriel holiday notification as already shown.</summary>
    public const ushort UiFlagHolidayShown = 0b0000_0001_0000_0000;
    /// <summary>Timed spell flag bit granting underwater breathing protection.</summary>
    public const ushort TimedSpellFlagWaterBreathing = 0b0000_0000_0000_0100;
    /// <summary>Breton race index (magic resistance).</summary>
    public const byte RaceBreton = 0;
    /// <summary>Nord race index (cold resistance).</summary>
    public const byte RaceNord = 2;
    /// <summary>Argonian race index (reduced swimming fatigue).</summary>
    public const byte RaceArgonian = 7;

    /// <summary>Computes octagonal approximate 2D distance max(|dx|, |dy|) + (min(|dx|, |dy|) &gt;&gt; 2).</summary>
    public static ushort ApproxDistance(int deltaX, int deltaY)
    {
        var rawX = (ushort)deltaX;
        var rawY = (ushort)deltaY;
        var absX = (short)rawX < 0 ? (ushort)(0u - rawX) : rawX;
        var absY = (short)rawY < 0 ? (ushort)(0u - rawY) : rawY;
        var minor = Math.Min(absX, absY);
        var major = Math.Max(absX, absY);
        return (ushort)((minor >> 2) + major);
    }

    /// <summary>Evaluates Willpower reduction, saving throw roll, and racial/timed elemental resistances for the player.</summary>
    public static short ApplyPlayerElementalResistance(
        ArenaRng rng,
        ElementType element,
        short amount,
        byte raceIndex,
        byte willpower,
        byte resistThreshold,
        byte timedResistFlags,
        byte[] elementFlagMasks)
    {
        var value = ReduceByWillpower(amount, willpower);

        if (value == 0)
            return 0;

        var elemIdx = (ushort)element;

        if (elemIdx >= ElementCount)
            return value;

        var roll = (byte)(rng.Next() % 100u);
        var penetrated = roll < resistThreshold;

        if (!penetrated)
            value = (short)(value >> 1);

        var hasRacialResist = (raceIndex == RaceNord && element == ElementType.Cold)
            || (raceIndex == RaceBreton && element == ElementType.Magic);

        if (hasRacialResist)
            return penetrated ? (short)(value >> 1) : (short)0;

        var flagMask = elemIdx < elementFlagMasks.Length ? elementFlagMasks[elemIdx] : (byte)0;

        if ((timedResistFlags & flagMask) != 0)
            value = penetrated ? (short)(value >> 1) : (short)0;

        return value;
    }

    /// <summary>Computes area/time/resting random encounter chance, matrix row, and effective night flag.</summary>
    public static (int Chance, int TableRow, bool EffectiveNight) ComputeEncounterOdds(
        ArenaAreaKind areaKind,
        int buildingKind,
        bool isBrokenIn,
        byte climateCode,
        bool isResting,
        bool initialNight,
        byte[] chances)
    {
        var tableRow = 7;
        var tableIndex = (int)areaKind;
        var nightOut = initialNight;

        if (areaKind == ArenaAreaKind.Interior)
        {
            var interior = ComputeInteriorEncounterOdds(buildingKind, isBrokenIn, isResting, tableRow, nightOut, chances);

            if (interior.HasValue)
                return interior.Value;

            tableIndex = 3;
        }

        if (tableIndex >= 2)
        {
            nightOut = false;

            if (isResting)
                tableIndex += 5;

            return (LookupChance(chances, tableIndex), tableRow, nightOut);
        }

        tableRow = tableIndex == 1 ? climateCode : 6;

        if (tableIndex != 1)
            nightOut = false;

        if (initialNight)
            tableIndex += 5;

        return (LookupChance(chances, tableIndex), tableRow, nightOut);
    }

    /// <summary>Returns whether <paramref name="input"/> is non-empty and consists solely of ASCII decimal digits.</summary>
    public static bool ValidateRestHoursDigits(string? input)
    {
        if (string.IsNullOrEmpty(input))
            return false;

        for (var i = 0; i < input.Length; i++)
        {
            if (input[i] < '0' || input[i] > '9')
                return false;
        }

        return true;
    }

    /// <summary>Formats the active field-rest top banner string from catalog banner templates.</summary>
    public static string FormatActiveRestBanner(bool isCountdown, int hours, RestBannerFormats banners)
    {
        var count = Math.Max(0, hours);
        var fmt = isCountdown
            ? (count == 1 ? banners.HourLeft : banners.HoursLeft)
            : (count == 1 ? banners.HourPassed : banners.HoursPassed);
        var num = count.ToString(CultureInfo.InvariantCulture);
        return fmt.Replace("%u", num, StringComparison.Ordinal).Replace("%d", num, StringComparison.Ordinal);
    }

    /// <summary>Removes incomplete sidequests with zero remaining hours on daily rollover.</summary>
    public static void PruneExpiredDailyQuests(List<SideQuestEntry> quests)
    {
        for (var i = quests.Count - 1; i >= 0; i--)
        {
            if (!quests[i].IsCompleted && quests[i].RemainingHours <= 0)
                quests.RemoveAt(i);
        }
    }

    /// <summary>Decrements remaining hours on active sidequests and removes any that expire.</summary>
    public static void StepHourlyQuests(List<SideQuestEntry> quests)
    {
        for (var i = quests.Count - 1; i >= 0; i--)
        {
            var q = quests[i];

            if (q.IsCompleted)
                continue;

            var remaining = q.RemainingHours - 1;

            if (remaining <= 0)
                quests.RemoveAt(i);
            else quests[i] = q with { RemainingHours = remaining };
        }
    }

    /// <summary>Removes tavern room rentals whose expiration minute has passed.</summary>
    public static void PruneExpiredRentedRooms(List<RentedRoomRecord> rooms, uint nowMinutes)
    {
        for (var i = rooms.Count - 1; i >= 0; i--)
        {
            if ((int)(rooms[i].ExpiresAtMinute - nowMinutes) <= 0)
                rooms.RemoveAt(i);
        }
    }

    private static short ReduceByWillpower(short amount, byte willpower)
    {
        var willReduction = (ushort)(willpower / WillpowerDivisor);

        if (amount >= 0)
        {
            var reduced = (short)((ushort)amount - willReduction);
            return reduced <= 0 ? (short)0 : reduced;
        }

        var raised = (short)((ushort)amount + willReduction);
        return raised >= 0 ? (short)0 : raised;
    }

    private static (int Chance, int TableRow, bool EffectiveNight)? ComputeInteriorEncounterOdds(
        int buildingKind, bool isBrokenIn, bool isResting, int tableRow, bool nightOut, byte[] chances)
    {
        if (buildingKind < WorldGeography.BuildingKindCrypt)
        {
            if (!isBrokenIn)
                return (0, tableRow, nightOut);

            if (buildingKind != WorldGeography.BuildingKindMagesGuild)
                tableRow = 6;

            return (0x14, tableRow, false);
        }

        if (buildingKind == WorldGeography.BuildingKindCrypt)
            return isResting ? (LookupChance(chances, 7), tableRow, false) : (0, tableRow, true);

        return null;
    }

    private static int LookupChance(byte[] chances, int idx) => (uint)idx < (uint)chances.Length ? chances[idx] : 0;
}
