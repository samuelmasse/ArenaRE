namespace ArenaRE;

/// <summary>Effect slot counts and timed spell duration/strength arrays for an actor's active magic record.</summary>
public readonly record struct ActorMagicTimers(
    byte[] EffectCounts,
    ushort[] TimedDurations,
    ushort[] TimedStrengths);
