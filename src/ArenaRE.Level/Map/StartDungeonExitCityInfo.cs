namespace ArenaRE;

/// <summary>Resolved home-province exit city metadata when escaping the Imperial Dungeons.</summary>
public readonly record struct StartDungeonExitCityInfo(
    int RaceIndex,
    int ProvinceIndex,
    byte HomeLocationId,
    CityLocationInfo Location,
    string CityInfName);
