namespace ArenaRE;

/// <summary>Mutable spell-effect status, timed buffs, shield, fatigue, and derived stats attached to an actor Ent.</summary>
public class ActorMagicState(
    ActorMagicProfile profile,
    ActorMagicTimers timers,
    ushort statusFlags,
    ushort timedSpellFlags,
    int fatigue,
    PlayerDerivedStats derived)
{
    private ushort statusFlags = statusFlags;
    private ushort timedSpellFlags = timedSpellFlags;
    private ushort magicShield;
    private int fatigue = fatigue;
    private PlayerDerivedStats derived = derived;

    public ActorMagicProfile Profile => profile;
    public ActorMagicTimers Timers => timers;

    public ref ushort StatusFlags => ref statusFlags;
    public ref ushort TimedSpellFlags => ref timedSpellFlags;
    public ref ushort MagicShield => ref magicShield;
    public ref int Fatigue => ref fatigue;
    public ref PlayerDerivedStats Derived => ref derived;
}
