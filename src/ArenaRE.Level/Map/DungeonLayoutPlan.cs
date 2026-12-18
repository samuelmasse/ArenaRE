namespace ArenaRE;

/// <summary>Deterministic multi-floor procedural dungeon layout shared across all floors.</summary>
/// <param name="DungeonSeed">32-bit RNG seed captured after rolling floor count.</param>
/// <param name="MapWidth">Map width in tiles (chunksW &lt;&lt; 5; typically 64).</param>
/// <param name="MapHeight">Map height in tiles (chunksH &lt;&lt; 5; 32 for 2x1 provincial, 64 for 2x2 wild).</param>
/// <param name="LevelCount">Total floor count (1..2 standard, or 4 for Main Quest / Artifact slots).</param>
/// <param name="StairCells">Paired stair cell byte offsets (2 * LevelCount entries).</param>
/// <param name="PostLayoutRngSeed">32-bit RNG seed after layout setup completes.</param>
public readonly record struct DungeonLayoutPlan(
    uint DungeonSeed,
    ushort MapWidth,
    ushort MapHeight,
    ushort LevelCount,
    byte[] StairCells,
    uint PostLayoutRngSeed);
