namespace ArenaRE;

/// <summary>Player pose, map dimensions, and map/level flags decoded from a DOS SAVEGAME engine block.</summary>
public readonly record struct DosSaveEnginePose(
    Vec3i PlayerPos,
    ushort PlayerHeading,
    Vec2i MapSize,
    ushort MapFlags,
    ushort LevelFlags);
