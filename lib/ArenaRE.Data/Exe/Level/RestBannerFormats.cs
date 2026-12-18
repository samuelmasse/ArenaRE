namespace ArenaRE;

/// <summary>Field-camping countdown and elapsed-hour banner formats unpacked from the Arena executable.</summary>
public readonly record struct RestBannerFormats(
    string HourLeft,
    string HoursLeft,
    string HourPassed,
    string HoursPassed);
