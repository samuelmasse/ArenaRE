namespace ArenaRE;

/// <summary>Settlement identity fields resolved from CITYDATA and province indexing.</summary>
public readonly record struct CityLocationIdentity(
    int ProvinceIndex,
    int PackedLocationId,
    byte LocationIdLow,
    int LocalIndex,
    string LocationName,
    int LocationKind,
    int GridDimension,
    byte LocationFlags);
