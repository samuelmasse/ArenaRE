namespace ArenaRE;

/// <summary>Seven canonical Tamriel time-of-day display periods.</summary>
public enum TimeOfDayPeriod
{
    /// <summary>Exact midnight (00:00).</summary>
    Midnight = 0,
    /// <summary>Nighttime (00:01..02:59 and 21:00..23:59).</summary>
    Night = 1,
    /// <summary>Early morning (03:00..05:59).</summary>
    EarlyMorning = 2,
    /// <summary>Morning (06:00..11:59).</summary>
    Morning = 3,
    /// <summary>Exact noon (12:00).</summary>
    Noon = 4,
    /// <summary>Afternoon (12:01..17:59).</summary>
    Afternoon = 5,
    /// <summary>Evening (18:00..20:59).</summary>
    Evening = 6,
}
