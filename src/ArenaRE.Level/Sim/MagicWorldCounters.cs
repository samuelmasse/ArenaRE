namespace ArenaRE;

/// <summary>World-modification spell counters and tick timers for <see cref="LevelMagicState"/>.</summary>
public struct MagicWorldCounters
{
    /// <summary>Remaining wall spell charges (&gt; 0 Create Wall, &lt; 0 Passwall).</summary>
    public int WallSpellCount;

    /// <summary>Remaining floor spell charges (&gt; 0 Create Floor, &lt; 0 Create Pit).</summary>
    public int FloorSpellCount;

    /// <summary>Active Open Lock spell power (2000 = Skeleton's Key always-open).</summary>
    public int OpenSpellPower;

    /// <summary>Caster level recorded when Open Lock was cast.</summary>
    public int OpenSpellCasterLevel;

    /// <summary>Lock level recorded when Wizard Lock was cast.</summary>
    public int LockSpellLevel;

    /// <summary>Remaining ticks until a scheduled city guard encounter fires.</summary>
    public int GuardTimerTicks;

    /// <summary>Remaining ticks on the post-cast cooldown timer.</summary>
    public int CastCooldownTicks;

    /// <summary>Remaining ticks to display the latest status effect message.</summary>
    public int EffectMessageTimerTicks;
}
