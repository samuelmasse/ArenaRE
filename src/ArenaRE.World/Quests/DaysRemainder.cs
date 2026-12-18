namespace ArenaRE;

/// <summary>Result of converting Tamriel minutes into days and remainder minutes.</summary>
/// <param name="Days">Quotient whole days.</param>
/// <param name="RemainderMinutes">Remainder minutes in [0, 1439].</param>
public readonly record struct DaysRemainder(ushort Days, ushort RemainderMinutes);
