namespace ArenaRE;

/// <summary>Byte range and sub-chunk count for a single 0xF1FA FLIC frame.</summary>
public readonly record struct FlcFrameRecord(int ChunkDataOffset, int ChunkDataLength, int SubChunkCount);
