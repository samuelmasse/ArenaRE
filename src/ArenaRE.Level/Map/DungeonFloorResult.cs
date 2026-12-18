namespace ArenaRE;

/// <summary>Complete deterministically generated procedural dungeon floor.</summary>
/// <param name="Layout">Multi-floor dungeon layout plan shared across all floors.</param>
/// <param name="FloorIndex">Zero-based generated floor index.</param>
/// <param name="ChunkGroup">Selected RANDOM1.MIF tileset group base (0, 8, 16, or 24).</param>
/// <param name="Chunks">Ordered list of placed 32x32 chunk blocks.</param>
/// <param name="Planes">Assembled 128x128 floor, wall, and ceiling planes.</param>
/// <param name="Annotations">Merged locks, triggers, targets, and rebuilt static lights.</param>
/// <param name="StartPosition">Player start world position on floor 0.</param>
/// <param name="Stairs">Up/down stair tile coordinates and .INF descriptor filename.</param>
public readonly record struct DungeonFloorResult(
    DungeonLayoutPlan Layout,
    int FloorIndex,
    ushort ChunkGroup,
    IReadOnlyList<DungeonChunkPlacement> Chunks,
    DungeonFloorPlanes Planes,
    DungeonFloorAnnotations Annotations,
    DungeonStartPosition StartPosition,
    DungeonStairPlacement Stairs);
