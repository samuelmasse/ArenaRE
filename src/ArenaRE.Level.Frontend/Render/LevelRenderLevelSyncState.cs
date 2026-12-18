namespace ArenaRE;

/// <summary>Level transition change-detection state, effect tick accumulators, and dynamic projectile light handles.</summary>
public struct LevelRenderLevelSyncState
{
    /// <summary>Whether rasterizer trig tables have been loaded from catalog data.</summary>
    public bool TablesLoaded;
    /// <summary>Last synchronized INF descriptor reference.</summary>
    public InfDescriptor? CachedLevelInf;
    /// <summary>Last synchronized area kind.</summary>
    public ArenaAreaKind CachedAreaKind;
    /// <summary>Last synchronized map dimensions.</summary>
    public Vec2i CachedMapSize;
    /// <summary>Effect PIT tick accumulator in seconds.</summary>
    public double EffectsTickAccum;
    /// <summary>Last observed session clock PIT tick count for implicit stepping.</summary>
    public long LastSyncedPitTicks;
    /// <summary>Whether explicit <c>StepEffects</c> calls are driving effect ticks.</summary>
    public bool ExternalStepEffectsUsed;
    /// <summary>Active dynamic light handles reserved for glowing projectiles.</summary>
    public int[] ProjectileLightSlots;
}
