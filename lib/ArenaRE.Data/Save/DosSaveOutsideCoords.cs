namespace ArenaRE;

/// <summary>Saved wilderness and exterior return coordinates stored inside a DOS game-state block.</summary>
public readonly record struct DosSaveOutsideCoords(
    ushort WildOriginX,
    ushort WildOriginY,
    ushort WildSavedX,
    ushort WildSavedY,
    ushort WildSavedHeading,
    ushort OutsideX,
    ushort OutsideY);
