namespace ArenaRE;

/// <summary>Voxel wall corner and raised-wall texture tables unpacked from the Arena executable.</summary>
public readonly record struct VoxelRendererTables(
    short[] WallCornerTable,
    ushort[] RaisedTexVTable,
    byte[] RaisedTexHTable);
