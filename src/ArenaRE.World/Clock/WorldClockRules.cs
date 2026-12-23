namespace ArenaRE;

/// <summary>Pure Tamriel calendar period, holiday lookup, holiday pricing, and date formatting rules.</summary>
public static class WorldClockRules
{
    /// <summary>Classifies <paramref name="minutes"/> into one of Arena's 7 time-of-day periods.</summary>
    public static TimeOfDayPeriod GetTimeOfDayPeriod(uint minutes)
    {
        var minuteOfDay = (int)(minutes % WorldClock.MinutesPerDay);
        var hour = minuteOfDay / WorldClock.MinutesPerHour;
        var minute = minuteOfDay % WorldClock.MinutesPerHour;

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

    /// <summary>Searches sorted holiday days for <paramref name="minutes"/>.</summary>
    public static bool SearchHoliday(uint minutes, CalendarCatalog calendar, out int holidayIndex)
    {
        var dayOfYear = (int)((minutes % WorldClock.MinutesPerYear) / WorldClock.MinutesPerDay);

        if (dayOfYear > WorldClock.MaxHolidayDay)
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

    /// <summary>Resolves the active holiday shop record for <paramref name="minutes"/> when that day is a holiday.</summary>
    public static bool TryGetHolidayShopRecord(uint minutes, ExeDataCatalog catalog, out HolidayShopRecord record)
    {
        if (!SearchHoliday(minutes, catalog.Calendar, out var holidayIdx))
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

    /// <summary>Scales <paramref name="basePrice"/> by the active holiday quarter-multiplier at <paramref name="serviceOffset"/>.</summary>
    public static uint ComputeHolidayPrice(uint minutes, ExeDataCatalog catalog, uint basePrice, int serviceOffset)
    {
        if (!TryGetHolidayShopRecord(minutes, catalog, out var rec))
            return basePrice;

        uint factor = rec.GetServiceFactor(serviceOffset);
        var scaled = (basePrice * factor) >> 2;
        return scaled == 0 && factor != 0 ? 1u : scaled;
    }

    /// <summary>Formats a Tamriel calendar date string from year, 0-based month, and 0-based day.</summary>
    public static string FormatDate(int year, int month, int day, CalendarCatalog calendar)
    {
        var displayDay = day + 1;
        var weekday = calendar.WeekdayNames[displayDay % calendar.WeekdayNames.Count];
        var monthName = calendar.MonthNames[Math.Clamp(month, 0, calendar.MonthNames.Count - 1)];
        var ordinal = GetOrdinal(displayDay, calendar.Ordinals);
        return $"{weekday}, {displayDay}{ordinal} of {monthName} in the year 3E {year}";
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
}
