namespace ArenaRE;

/// <summary>Active combat tick cooldown counters and low-HP HUD redraw serial.</summary>
public struct CombatCooldowns
{
    /// <summary>Remaining bow reload ticks.</summary>
    public int BowCooldownTicks;

    /// <summary>Remaining post-hit attack cooldown ticks.</summary>
    public int AttackCooldownTicks;

    /// <summary>Remaining delay ticks before playing the guard call vocal.</summary>
    public int GuardDelayTicks;

    /// <summary>Monotonically incremented whenever low-HP status requests an interface redraw.</summary>
    public int LowHpRedrawSerial;
}
