namespace ArenaRE;

/// <summary>Single Temple affliction cure option.</summary>
/// <param name="Kind">Curable affliction kind.</param>
/// <param name="Name">Unpacked display label.</param>
/// <param name="BaseCost">Pre-holiday gold cost.</param>
/// <param name="Cost">Holiday-scaled gold cost.</param>
public readonly record struct TempleAfflictionOption(
    TempleAfflictionKind Kind,
    string Name,
    ushort BaseCost,
    uint Cost);
