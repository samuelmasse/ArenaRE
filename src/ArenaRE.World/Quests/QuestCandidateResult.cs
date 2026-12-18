namespace ArenaRE;

/// <summary>Selected free candidate tile from a dungeon target coordinate list.</summary>
/// <param name="TableByteOffset">Byte offset inside the target coordinate table.</param>
/// <param name="SquareOffset">Packed wall-plane square offset.</param>
/// <param name="TileX">Map column coordinate.</param>
/// <param name="TileY">Map row coordinate.</param>
public readonly record struct QuestCandidateResult(ushort TableByteOffset, ushort SquareOffset, byte TileX, byte TileY);
