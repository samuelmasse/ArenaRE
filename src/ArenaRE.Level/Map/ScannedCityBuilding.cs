namespace ArenaRE;

/// <summary>Single scanned city building doorway with encoded tile square and unique rolled name indices.</summary>
public readonly record struct ScannedCityBuilding(
    ushort EncodedSquare,
    Vec2i Tile,
    byte First,
    byte Second);
