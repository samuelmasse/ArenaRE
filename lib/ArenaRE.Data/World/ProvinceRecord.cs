namespace ArenaRE;

/// <summary>Single province record inside CITYDATA.</summary>
public readonly record struct ProvinceRecord(
    string Name,
    Box2i MapBounds,
    IReadOnlyList<CityLocationRecord> Locations);
