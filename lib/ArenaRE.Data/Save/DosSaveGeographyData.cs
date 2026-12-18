namespace ArenaRE;

/// <summary>Primary active location and climate fields stored inside a DOS game-state block.</summary>
public readonly record struct DosSaveGeographyData(
    byte AreaKind,
    string LocationName,
    string MifName,
    byte ProvinceIndex,
    byte LocationKind,
    ushort LocationId,
    byte ClimateCode,
    byte RegionQuadrantByte);
