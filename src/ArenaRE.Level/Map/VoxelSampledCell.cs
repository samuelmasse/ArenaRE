namespace ArenaRE;

/// <summary>Result of sampling the 16x16 collision mask under a world coordinate.</summary>
/// <param name="CellValue">Collision cell tag (0 = passable, 0xB0 = closed door, otherwise wall/flat/chasm tag).</param>
/// <param name="CellIndexOrSquare">Sampled 0..255 mask cell index, or opened packed square offset when a door opened.</param>
/// <param name="OpenedDoor">Whether a creature automatically opened an unlocked closed door during sampling.</param>
/// <param name="OpenedDoorTile">Tile coordinate of the unlocked door opened during sampling.</param>
public readonly record struct VoxelSampledCell(
    byte CellValue,
    int CellIndexOrSquare,
    bool OpenedDoor,
    Vec2i OpenedDoorTile);
