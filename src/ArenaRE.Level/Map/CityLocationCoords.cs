namespace ArenaRE;

/// <summary>Settlement map coordinates, climate index, weather quadrant, and procedural seeds.</summary>
public readonly record struct CityLocationCoords(
    Vec2i LocalMapPosition,
    Vec2i WorldMapPosition,
    ushort MapRow,
    byte ClimateCode,
    byte RegionQuadrant,
    ushort CitySeedWord,
    uint LocationSeed);
