namespace ArenaRE;

/// <summary>Rest and camping status messages unpacked from the Arena executable.</summary>
public readonly record struct RestMessagesCatalog(
    string EnemiesInterrupted,
    string EnemiesNear,
    string NotHere,
    string NoRoom,
    string RoomExpired,
    string RoomOnlyHoursFormat,
    string Rested,
    string Done);
