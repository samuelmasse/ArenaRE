namespace ArenaRE;

/// <summary>Per-tick AI cooldowns, movement phase, and sprite orientation state carried by an actor Ent.</summary>
public struct ActorBehavior
{
    public int IdlePhase;
    public int TalkHoldTicks;
    public int RegenMinuteAccum;
    public int RangedCooldown;
    public byte ViewSector;
    public byte SpriteState;
}
