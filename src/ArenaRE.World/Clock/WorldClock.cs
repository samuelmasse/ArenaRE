namespace ArenaRE;

/// <summary>18.2065 Hz PIT tick and Tamriel calendar tracker.</summary>
[World]
public class WorldClock
{
    /// <summary>IBM PC 8253 PIT IRQ0 frequency in Hz (1193182 / 65536).</summary>
    public const double PitTickHz = 1193182.0 / 65536.0;
    /// <summary>Real-time duration of one PIT tick in seconds.</summary>
    public const double SecondsPerPitTick = 1.0 / PitTickHz;
    /// <summary>Number of PIT ticks per Tamriel game minute (90).</summary>
    public const int TicksPerGameMinute = 90;
    /// <summary>Tamriel minutes per hour (60).</summary>
    public const int MinutesPerHour = 60;
    /// <summary>Tamriel minutes per day (1440).</summary>
    public const int MinutesPerDay = 1440;
    /// <summary>Tamriel minutes per 30-day month (43200).</summary>
    public const int MinutesPerMonth = 43200;
    /// <summary>Tamriel minutes per 7-day week (10080).</summary>
    public const int MinutesPerWeek = 10080;
    /// <summary>Tamriel minutes per 360-day year (518400).</summary>
    public const int MinutesPerYear = 518400;
    /// <summary>Third Era epoch year corresponding to <c>TotalMinutes == 0</c> (3E 389).</summary>
    public const int BaseCalendarYear = 389;
    /// <summary>Default new-game clock timestamp: 1st of Hearthfire, 3E 389, 12:00 noon.</summary>
    public const uint StartingTotalMinutes = 0x000548D0u;
    /// <summary>First daytime hour (06:00).</summary>
    public const int DayStartHour = 6;
    /// <summary>First nighttime hour (18:00).</summary>
    public const int NightStartHour = 18;
    /// <summary>Fixed noon timestamp used when <see cref="FixedSkyNoon"/> is set (720).</summary>
    public const uint FixedSkyMinutes = 720u;
    /// <summary>5-bit sky and moon day wrap mask.</summary>
    public const int SkyDayMask = 0b0001_1111;
    /// <summary>Fixed-point bit shift applied to minute-of-day in <see cref="SkyTime"/> (10).</summary>
    public const int SkyTimeShift = 10;
    /// <summary>First holiday day-of-year triggering elevated nighttime encounter rate (243).</summary>
    public const int HolidayDayFirst = 243;
    /// <summary>Second holiday day-of-year triggering elevated nighttime encounter rate (283).</summary>
    public const int HolidayDaySecond = 283;
    /// <summary>Nighttime random encounter percentage override on holiday nights (25%).</summary>
    public const int HolidayNightEncounterChance = 25;
    /// <summary>Maximum day-of-year checked when searching Tamriel holidays (344).</summary>
    public const int MaxHolidayDay = 344;
    /// <summary>Base TEMPLATE.DAT text ID for daily holiday popup notices (47).</summary>
    public const int HolidayTextBase = 47;
    /// <summary>Retention window in Tamriel minutes for failed quest history entries (100 days).</summary>
    public const uint FailedQuestRetentionMinutes = 144000u;

    private uint totalMinutes = StartingTotalMinutes;
    private SkyClockState skyClock = new()
    {
        SkyDay = (int)((StartingTotalMinutes / MinutesPerDay) & SkyDayMask),
        SkyTime = (int)(((StartingTotalMinutes % MinutesPerDay) << SkyTimeShift) / MinutesPerDay),
    };
    private double tickAccumulator;
    private uint pitTicks;
    private uint lastMinuteTick;
    private uint biosTicks = 0x0000_1336u;

    /// <summary>Gets total elapsed Tamriel minutes since 3E 389 Day 0 00:00.</summary>
    public uint TotalMinutes => totalMinutes;
    /// <summary>Gets the current Third Era calendar year (e.g. 389).</summary>
    public int Year => (int)(totalMinutes / MinutesPerYear) + BaseCalendarYear;
    /// <summary>Gets the 0-based month index (0..11).</summary>
    public int Month => Math.Min(11, (int)(totalMinutes % MinutesPerYear) / MinutesPerMonth);
    /// <summary>Gets the 0-based day of the month (0..29; display adds +1).</summary>
    public int Day => ((int)(totalMinutes % MinutesPerYear) - Month * MinutesPerMonth) / MinutesPerDay;
    /// <summary>Gets the hour of day (0..23).</summary>
    public int Hour => MinuteOfDay / MinutesPerHour;
    /// <summary>Gets the 12-hour display hour (1..12).</summary>
    public int Hour12 => (Hour % 12) == 0 ? 12 : Hour % 12;
    /// <summary>Gets the minute of the hour (0..59).</summary>
    public int Minute => (int)(totalMinutes % MinutesPerHour);
    /// <summary>Gets the 0..1439 minute of the current day.</summary>
    public int MinuteOfDay => (int)(totalMinutes % MinutesPerDay);
    /// <summary>Gets the 0..359 day of year.</summary>
    public int DayOfYear => (int)((totalMinutes % MinutesPerYear) / MinutesPerDay);
    /// <summary>Gets the wrapping 8-bit Tamriel week counter.</summary>
    public byte WeekByte => (byte)(totalMinutes / MinutesPerWeek);
    /// <summary>Gets the current 7-band time-of-day period.</summary>
    public TimeOfDayPeriod Period => GetTimeOfDayPeriod(totalMinutes);
    /// <summary>Gets the 5-bit sky and moon day index (0..31).</summary>
    public int SkyDay => skyClock.SkyDay;
    /// <summary>Gets the 0..1023 sky clock fraction used for daylight and star transitions.</summary>
    public int SkyTime => skyClock.SkyTime;
    /// <summary>Gets whether it is currently nighttime (before 06:00 or from 18:00 onward).</summary>
    public bool IsNight => Hour < DayStartHour || Hour >= NightStartHour;
    /// <summary>Gets whether today is one of the two holiday nights with a 25% encounter override.</summary>
    public bool IsHolidayNightEncounterDay => DayOfYear is HolidayDayFirst or HolidayDaySecond;
    /// <summary>Gets the current 18.2 Hz PIT tick counter.</summary>
    public uint PitTicks => pitTicks;
    /// <summary>Gets the PIT tick counter at the last minute boundary.</summary>
    public uint LastMinuteTick => lastMinuteTick;
    /// <summary>Gets whether at least one full 90-tick Tamriel minute has elapsed since the last minute tick.</summary>
    public bool HasElapsedMinute => (ushort)(pitTicks - lastMinuteTick) >= TicksPerGameMinute;
    /// <summary>Gets the monotonic 18.2 Hz BIOS tick counter preserved across area transitions.</summary>
    public uint BiosTicks => biosTicks;

    /// <summary>Gets a reference to whether sky lighting is locked to noon (interiors and palaces).</summary>
    public ref bool FixedSkyNoon => ref skyClock.FixedSkyNoon;

    /// <summary>Sets the monotonic BIOS tick counter directly.</summary>
    public void SetBiosTicks(uint newBiosTicks) => biosTicks = newBiosTicks;

    /// <summary>Advances the monotonic BIOS tick counter by <paramref name="count"/> ticks without changing area ticks.</summary>
    public void AdvanceBiosTicks(uint count) => biosTicks += count;

    /// <summary>Restores the PIT tick counter and minute-boundary watermark from a deterministic checkpoint.</summary>
    public void SetPitTicks(uint newPitTicks, uint newLastMinuteTick)
    {
        pitTicks = newPitTicks;
        lastMinuteTick = newLastMinuteTick;
        tickAccumulator = 0.0;
    }

    /// <summary>Resets <see cref="PitTicks"/> to 0 without altering <see cref="LastMinuteTick"/>.</summary>
    public void ResetPitTicksOnly()
    {
        pitTicks = 0;
        tickAccumulator = 0.0;
    }

    /// <summary>Sets total Tamriel minutes and synchronizes the latched sky clock.</summary>
    public void SetTotalMinutes(uint minutes)
    {
        totalMinutes = minutes;
        UpdateSkyTime();
    }

    /// <summary>Restores the latched sky day (0..31) and sky time (0..1023) directly from a snapshot.</summary>
    public void SetSkyClock(int day, int time)
    {
        skyClock.SkyDay = day & SkyDayMask;
        skyClock.SkyTime = Math.Clamp(time, 0, 1023);
    }

    /// <summary>Advances the clock by exactly one Tamriel minute and returns boundary crossing deltas.</summary>
    public ClockAdvanceResult AdvanceOneMinute() => AdvanceMinutes(1u);

    /// <summary>Advances the clock by <paramref name="hours"/> Tamriel hours and returns boundary crossing deltas.</summary>
    public ClockAdvanceResult AdvanceHours(uint hours) =>
        hours == 0 ? default : AdvanceMinutes(hours * (uint)MinutesPerHour);

    /// <summary>Advances the clock by <paramref name="minutes"/> game minutes and returns boundary deltas.</summary>
    public ClockAdvanceResult AdvanceMinutes(uint minutes)
    {
        if (minutes == 0)
            return default;

        var prevTotal = totalMinutes;
        var prevHour = prevTotal / MinutesPerHour;
        var prevDay = prevTotal / MinutesPerDay;
        var prevWeek = prevTotal / MinutesPerWeek;
        var prevWeekByte = WeekByte;
        var prevCalendarDay = Day;

        totalMinutes = prevTotal + minutes;
        UpdateSkyTime();

        var hoursElapsed = (int)(totalMinutes / MinutesPerHour - prevHour);
        var daysElapsed = (int)(totalMinutes / MinutesPerDay - prevDay);
        var weeksElapsed = (int)(totalMinutes / MinutesPerWeek - prevWeek);
        var crossedMidnight = daysElapsed > 0 || Day != prevCalendarDay;
        var crossedWeek = WeekByte != prevWeekByte;

        return new((int)minutes, hoursElapsed, daysElapsed, crossedMidnight, crossedWeek, weeksElapsed);
    }

    /// <summary>Recomputes and latches the current sky day (0..31) and sky time (0..1023).</summary>
    public (int SkyDay, int SkyTime) UpdateSkyTime()
    {
        var effectiveMinutes = skyClock.FixedSkyNoon ? FixedSkyMinutes : totalMinutes;
        skyClock.SkyDay = (int)((effectiveMinutes / MinutesPerDay) & SkyDayMask);
        skyClock.SkyTime = (int)(((effectiveMinutes % MinutesPerDay) << SkyTimeShift) / MinutesPerDay);
        return (skyClock.SkyDay, skyClock.SkyTime);
    }

    /// <summary>Advances the 18.2065 Hz PIT tick counter by <paramref name="count"/> ticks without consuming minutes.</summary>
    public void AdvancePitTicks(uint count)
    {
        pitTicks += count;
        biosTicks += count;
    }

    /// <summary>Consumes a 90-tick Tamriel game minute when elapsed ticks reach the minute interval.</summary>
    public ClockAdvanceResult ConsumeElapsedMinutes()
    {
        var sinceMinute = (ushort)(pitTicks - lastMinuteTick);

        if (sinceMinute < TicksPerGameMinute)
            return default;

        lastMinuteTick = pitTicks;
        return AdvanceMinutes(1u);
    }

    /// <summary>Accumulates real-time seconds into 18.2065 Hz PIT ticks and advances game minutes every 90 ticks.</summary>
    public ClockAdvanceResult AccumulateRealTime(double deltaSeconds, out int pitTickDelta)
    {
        tickAccumulator += deltaSeconds;
        pitTickDelta = 0;

        while (tickAccumulator >= SecondsPerPitTick)
        {
            tickAccumulator -= SecondsPerPitTick;
            pitTicks++;
            biosTicks++;
            pitTickDelta++;
        }

        return pitTickDelta == 0 ? default : ConsumeElapsedMinutes();
    }

    /// <summary>Classifies <see cref="TotalMinutes"/> into one of Arena's 7 time-of-day periods.</summary>
    public TimeOfDayPeriod GetTimeOfDayPeriod() => GetTimeOfDayPeriod(totalMinutes);

    /// <summary>Classifies <paramref name="minutes"/> into one of Arena's 7 time-of-day periods.</summary>
    public static TimeOfDayPeriod GetTimeOfDayPeriod(uint minutes)
    {
        var minuteOfDay = (int)(minutes % MinutesPerDay);
        var hour = minuteOfDay / MinutesPerHour;
        var minute = minuteOfDay % MinutesPerHour;

        if (hour >= 12)
        {
            var pmHour = hour - 12;

            if (pmHour == 0 && minute == 0)
                return TimeOfDayPeriod.Noon;

            if (pmHour < 6)
                return TimeOfDayPeriod.Afternoon;

            return pmHour < 9 ? TimeOfDayPeriod.Evening : TimeOfDayPeriod.Night;
        }

        if (hour == 0 && minute == 0)
            return TimeOfDayPeriod.Midnight;

        if (hour < 3)
            return TimeOfDayPeriod.Night;

        return hour < 6 ? TimeOfDayPeriod.EarlyMorning : TimeOfDayPeriod.Morning;
    }

    /// <summary>Formats the current clock time and period using period labels from <paramref name="clockCatalog"/>.</summary>
    public string FormatTimeOfDay(ClockAndPlayerCatalog clockCatalog)
    {
        var period = GetTimeOfDayPeriod(totalMinutes);
        return $"{Hour12}:{Minute:D2} {clockCatalog.TimeOfDayPeriodLabels[(int)period]}";
    }

    /// <summary>Returns the holiday index (0..14) if today is a Tamriel holiday, or -1 otherwise.</summary>
    public int GetHolidayIndex(CalendarCatalog calendar) =>
        SearchHoliday(calendar, out var holidayIndex) ? holidayIndex : -1;

    /// <summary>Returns whether today is one of Tamriel's 15 calendar holidays.</summary>
    public bool IsHoliday(CalendarCatalog calendar) => SearchHoliday(calendar, out _);

    /// <summary>Searches sorted holiday days for today's day-of-year.</summary>
    public bool SearchHoliday(CalendarCatalog calendar, out int holidayIndex) =>
        SearchHoliday(totalMinutes, calendar, out holidayIndex);

    /// <summary>Searches sorted holiday days for <paramref name="minutes"/>.</summary>
    public static bool SearchHoliday(uint minutes, CalendarCatalog calendar, out int holidayIndex)
    {
        var dayOfYear = (int)((minutes % MinutesPerYear) / MinutesPerDay);

        if (dayOfYear > MaxHolidayDay)
        {
            holidayIndex = -1;
            return false;
        }

        var days = calendar.HolidayDaysOfYear;

        for (var i = 0; i < days.Length; i++)
        {
            var entryDay = days[i];

            if (entryDay == dayOfYear)
            {
                holidayIndex = i;
                return true;
            }

            if (entryDay > dayOfYear || (i > 0 && entryDay == 0))
            {
                holidayIndex = -1;
                return false;
            }
        }

        holidayIndex = -1;
        return false;
    }

    /// <summary>Resolves today's holiday shop record when today is a Tamriel holiday.</summary>
    public bool TryGetHolidayShopRecord(ExeDataCatalog catalog, out HolidayShopRecord record)
    {
        if (!SearchHoliday(catalog.Calendar, out var holidayIdx))
        {
            record = default;
            return false;
        }

        var data = catalog.Tables.World.HolidayShopData;
        var baseOff = holidayIdx * WorldTables.HolidayEntryBytes;

        if (baseOff + WorldTables.HolidayEntryBytes > data.Length)
        {
            record = default;
            return false;
        }

        record = new(holidayIdx, data[baseOff], data[baseOff + 1], data[baseOff + 2], data[baseOff + 3],
            data[baseOff + 4], data[baseOff + 5]);
        return true;
    }

    /// <summary>Returns whether today is a holiday affecting <paramref name="shopLocationType"/>.</summary>
    public bool IsActiveShopHoliday(ExeDataCatalog catalog, byte shopLocationType) =>
        TryGetHolidayShopRecord(catalog, out var rec) && rec.ShopLocationType == shopLocationType;

    /// <summary>Scales <paramref name="basePrice"/> by the active holiday quarter-multiplier at <paramref name="serviceOffset"/>.</summary>
    public uint ComputeHolidayPrice(ExeDataCatalog catalog, uint basePrice, int serviceOffset)
    {
        if (!TryGetHolidayShopRecord(catalog, out var rec))
            return basePrice;

        uint factor = rec.GetServiceFactor(serviceOffset);
        var scaled = (basePrice * factor) >> 2;
        return scaled == 0 && factor != 0 ? 1u : scaled;
    }

    /// <summary>Applies today's holiday multiplier to <paramref name="basePrice"/> for <paramref name="shopLocationType"/>.</summary>
    public uint ApplyShopHolidayPrice(
        ExeDataCatalog catalog,
        uint basePrice,
        byte shopLocationType,
        int holidayServiceOffset)
    {
        if (shopLocationType == 0 || holidayServiceOffset <= 0 || !IsActiveShopHoliday(catalog, shopLocationType))
            return basePrice;

        return ComputeHolidayPrice(catalog, basePrice, holidayServiceOffset);
    }

    /// <summary>Formats the current Tamriel date string.</summary>
    public string FormatDate(CalendarCatalog calendar)
    {
        var displayDay = Day + 1;
        var weekday = calendar.WeekdayNames[displayDay % calendar.WeekdayNames.Count];
        var monthName = calendar.MonthNames[Math.Clamp(Month, 0, calendar.MonthNames.Count - 1)];
        var ordinal = GetOrdinal(displayDay, calendar.Ordinals);
        return $"{weekday}, {displayDay}{ordinal} of {monthName} in the year 3E {Year}";
    }

    private static string GetOrdinal(int day, IReadOnlyList<string> ordinals)
    {
        if (ordinals.Count < 10)
            return "th";

        var mod100 = day % 100;

        if (mod100 is >= 11 and <= 13)
            return ordinals[0];

        return ordinals[day % 10];
    }

    private struct SkyClockState
    {
        public bool FixedSkyNoon;
        public int SkyDay;
        public int SkyTime;
    }
}
