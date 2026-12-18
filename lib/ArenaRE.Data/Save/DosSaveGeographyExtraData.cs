namespace ArenaRE;

/// <summary>Location seeds, regional weather bytes, building kind, fog flag, and exterior coordinates in a DOS save.</summary>
public readonly record struct DosSaveGeographyExtraData(
    uint LocationNameSeed,
    ushort CitySeedWord,
    uint LocationSeed,
    byte[] WeatherByRegion,
    byte BuildingKind,
    bool IsOutdoorFog,
    DosSaveOutsideCoords OutsideCoords);
