namespace ArenaRE;

/// <summary>Travel route distance, arrival date, and selection prompt formats unpacked from the executable.</summary>
public readonly record struct TravelMapRouteFormats(
    string DistanceFormat,
    string ArrivalPrefixFormat,
    string AlreadyHereFormat,
    string SelectDestMessage);
