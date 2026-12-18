namespace ArenaRE;

/// <summary>Travel arrival banner, title, weather, and day format strings unpacked from the executable.</summary>
public readonly record struct TravelMapArrivalFormats(
    string ArrivalPrefix,
    string ArrivalDatePrefix,
    string ArrivalDaysFormat,
    string DungeonTitleFormat,
    string ImperialTitleFormat,
    string PlaceTitleFormat,
    string WeatherPrefix,
    string DaysFormat);
