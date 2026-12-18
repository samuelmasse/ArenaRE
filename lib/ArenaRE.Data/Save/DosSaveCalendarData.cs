namespace ArenaRE;

/// <summary>Calendar timestamp fields stored inside a DOS game-state save block.</summary>
public readonly record struct DosSaveCalendarData(
    uint TotalMinutes,
    ushort Year,
    ushort Month,
    ushort Day,
    ushort Hour,
    ushort Minute);
