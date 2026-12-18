namespace ArenaRE;

/// <summary>One 32x32 procedural dungeon chunk placement inside the 128x128 tile grid.</summary>
/// <param name="MapOffset">Byte offset inside the 128x128 word map (row * 0x2000 + col * 0x0040).</param>
/// <param name="BlockIndex">Zero-based level index inside RANDOM1.MIF (0..31).</param>
/// <param name="ChunkCol">Chunk column index (0..3).</param>
/// <param name="ChunkRow">Chunk row index (0..3).</param>
public readonly record struct DungeonChunkPlacement(ushort MapOffset, ushort BlockIndex, int ChunkCol, int ChunkRow);
