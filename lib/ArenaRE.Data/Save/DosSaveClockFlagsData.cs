namespace ArenaRE;

/// <summary>Session flags, automap ring index, wilderness seed, and clock fields stored inside a DOS save block.</summary>
public readonly record struct DosSaveClockFlagsData(
    ushort GameFlags,
    ushort PendingFlags,
    ushort UiFlags,
    byte AutomapNextSlot,
    uint WildSeed,
    byte WeekByte,
    DosSaveCalendarData Calendar);
