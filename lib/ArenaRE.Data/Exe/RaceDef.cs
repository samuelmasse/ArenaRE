namespace ArenaRE;

/// <summary>Static definition of one of the 8 playable races and its Tamriel province extracted from ACD.EXE.</summary>
public readonly record struct RaceDef(
    int Index,
    string Name,
    string PluralName,
    string ProvinceName,
    byte[] MaleBaseAttrs256,
    byte[] FemaleBaseAttrs256,
    Box2i ProvinceMapBounds);
