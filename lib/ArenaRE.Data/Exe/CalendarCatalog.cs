namespace ArenaRE;

/// <summary>Static Tamriel calendar names and holiday table extracted from ACD.EXE.</summary>
public readonly record struct CalendarCatalog(
    IReadOnlyList<string> MonthNames,
    IReadOnlyList<string> WeekdayNames,
    IReadOnlyList<string> Ordinals,
    short[] HolidayDaysOfYear);
