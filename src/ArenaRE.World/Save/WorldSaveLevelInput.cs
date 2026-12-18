namespace ArenaRE;

/// <summary>Level geometry, pose, and optional metadata supplied when capturing a save snapshot.</summary>
public readonly record struct WorldSaveLevelInput(
    ushort[] WallPlane,
    ushort[] FloorPlane,
    ushort[] CeilingPlane,
    Vec3i PlayerPos,
    int Heading,
    string? InfName,
    Vec2i? MapSize,
    ushort? MapFlags)
{
    /// <summary>Creates a level save input with only the required planes and player pose.</summary>
    public WorldSaveLevelInput(
        ushort[] wallPlane,
        ushort[] floorPlane,
        ushort[] ceilingPlane,
        Vec3i playerPos,
        int heading)
        : this(wallPlane, floorPlane, ceilingPlane, playerPos, heading, null, null, null) { }
}
