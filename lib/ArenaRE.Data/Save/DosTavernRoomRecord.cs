namespace ArenaRE;

/// <summary>Decoded 6-byte tavern rented room file (IN*.00..09).</summary>
public readonly record struct DosTavernRoomRecord(ushort HoursLeft, uint TimeLimitMinutes);
