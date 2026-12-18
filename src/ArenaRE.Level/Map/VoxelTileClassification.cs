namespace ArenaRE;

/// <summary>Result of classifying a MAP1 or low-height FLOR tile for 16x16 sub-tile collision.</summary>
/// <param name="IsBlocking">Whether the tile stamps a blocking shape into the 16x16 collision mask.</param>
/// <param name="ShapeKind">Collision shape identifier (ShapeKindNone..ShapeKindHalfB).</param>
/// <param name="FillByte">Non-zero cell tag stamped into the collision mask when blocking.</param>
public readonly record struct VoxelTileClassification(bool IsBlocking, int ShapeKind, byte FillByte);
