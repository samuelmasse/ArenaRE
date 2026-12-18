namespace ArenaRE;

/// <summary>Auxiliary 56-byte LocationRecord coordinates and city grid dimensions in a DOS SAVEENGN game-state block.</summary>
public readonly record struct DosSaveLocationExtra(
    byte GridDimension,
    byte StartX,
    byte StartY,
    ushort LocalX,
    ushort LocalY,
    ushort MapRowY,
    ushort WorldX,
    ushort WorldY);
