namespace ArenaRE;

/// <summary>Player starting world position on floor 0 of a procedural dungeon.</summary>
/// <param name="PosX">Starting X world coordinate in 128-unit/tile coordinates.</param>
/// <param name="PosY">Starting Y world coordinate in 128-unit/tile coordinates.</param>
public readonly record struct DungeonStartPosition(ushort PosX, ushort PosY);
