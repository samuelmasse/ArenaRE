namespace ArenaRE;

/// <summary>Flight timing, heading, flat, and lighting state carried by a lingering projectile across a building exit.</summary>
public readonly record struct CarriedProjectileFlight(
    ushort DelayTicks,
    byte LifeTicks,
    byte FlightFlat,
    ushort HeadingX2,
    byte Flags,
    ushort LightRadius,
    bool HasDynamicLight);
