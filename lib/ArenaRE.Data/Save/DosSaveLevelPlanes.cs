namespace ArenaRE;

/// <summary>Three 128x128 16-bit voxel planes stored in SAVEGAME.0x.</summary>
public readonly record struct DosSaveLevelPlanes(ushort[] WallPlane, ushort[] FloorPlane, ushort[] CeilingPlane);
