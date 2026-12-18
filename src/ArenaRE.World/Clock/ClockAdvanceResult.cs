namespace ArenaRE;

/// <summary>Elapsed minute, hour, day, midnight, and week boundary deltas returned by <see cref="WorldClock"/>.</summary>
/// <param name="MinutesElapsed">Number of elapsed game minutes.</param>
/// <param name="HoursElapsed">Number of elapsed hour boundaries.</param>
/// <param name="DaysElapsed">Number of elapsed calendar day boundaries.</param>
/// <param name="CrossedMidnight">Whether one or more midnight boundaries were crossed.</param>
/// <param name="CrossedWeek">Whether the wrapping 8-bit week counter changed.</param>
/// <param name="WeeksElapsed">Number of elapsed 7-day week boundaries.</param>
public readonly record struct ClockAdvanceResult(
    int MinutesElapsed,
    int HoursElapsed,
    int DaysElapsed,
    bool CrossedMidnight,
    bool CrossedWeek,
    int WeeksElapsed)
{
    /// <summary>Creates a clock advance result from elapsed minute, hour, and day counts.</summary>
    public ClockAdvanceResult(int minutesElapsed, int hoursElapsed, int daysElapsed)
        : this(minutesElapsed, hoursElapsed, daysElapsed, daysElapsed > 0, false, 0) { }

    /// <summary>Deconstructs elapsed minute, hour, and day counts.</summary>
    public void Deconstruct(out int minutesElapsed, out int hoursElapsed, out int daysElapsed)
    {
        minutesElapsed = MinutesElapsed;
        hoursElapsed = HoursElapsed;
        daysElapsed = DaysElapsed;
    }
}
