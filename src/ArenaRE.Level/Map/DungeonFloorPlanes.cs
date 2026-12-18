namespace ArenaRE;

/// <summary>Assembled 128x128 floor, wall, and ceiling planes for a procedural dungeon floor.</summary>
/// <param name="FloorPlane">Assembled 128x128 FLOR tile plane.</param>
/// <param name="WallPlane">Assembled 128x128 MAP1 wall/object plane.</param>
/// <param name="CeilingPlane">128x128 MAP2 ceiling plane.</param>
public readonly record struct DungeonFloorPlanes(ushort[] FloorPlane, ushort[] WallPlane, ushort[] CeilingPlane);
