namespace ArenaRE;

/// <summary>Mutable in-flight simulation state attached to an active spell or arrow projectile Ent.</summary>
public class ProjectileFlight(
    int castSlot,
    ushort delayTicks,
    byte lifeTicks,
    byte flightFlat,
    ushort headingX2,
    int lightSlot,
    ProjectileFlightFlags flags,
    MagicCastSnapshot castSnapshot)
{
    private int castSlot = castSlot;
    private ushort delayTicks = delayTicks;
    private byte lifeTicks = lifeTicks;
    private ProjectileFlightFlags flags = flags;

    public byte FlightFlat => flightFlat;
    public ushort HeadingX2 => headingX2;
    public int LightSlot => lightSlot;
    public MagicCastSnapshot CastSnapshot => castSnapshot;

    public bool IsLightMissile => (flags & ProjectileFlightFlags.IsLightMissile) != 0;
    public bool IsArrow => (flags & ProjectileFlightFlags.IsArrow) != 0;
    public bool Explodes => (flags & ProjectileFlightFlags.Explodes) != 0;
    public bool IsCreatureShot => (flags & ProjectileFlightFlags.IsCreatureShot) != 0;

    public ref int CastSlot => ref castSlot;
    public ref ushort DelayTicks => ref delayTicks;
    public ref byte LifeTicks => ref lifeTicks;
    public ref ProjectileFlightFlags Flags => ref flags;
}
