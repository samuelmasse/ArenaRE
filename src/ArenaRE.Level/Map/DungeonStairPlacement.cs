namespace ArenaRE;

/// <summary>Stair tile coordinates and .INF descriptor name for a procedural dungeon floor.</summary>
/// <param name="UpStairTile">Tile coordinate of the up stair on this floor.</param>
/// <param name="DownStairTile">Tile coordinate of the down stair on this floor, or null on the final floor.</param>
/// <param name="InfoFileName">Resolved dungeon .INF descriptor filename.</param>
public readonly record struct DungeonStairPlacement(Vec2i UpStairTile, Vec2i? DownStairTile, string InfoFileName);
