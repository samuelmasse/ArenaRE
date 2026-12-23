namespace ArenaRE;

/// <summary>Playthrough-scoped player timed-spell duration/strength tables and status effect refcounts.</summary>
public class PlayerSpellTimers
{
    /// <summary>Number of timed spell flag bit slots.</summary>
    public const int TimedFlagBitCount = 16;
    /// <summary>Number of active effect kind reference counters.</summary>
    public const int EffectKindCount = 11;

    private readonly ushort[] timedDurations = new ushort[TimedFlagBitCount];
    private readonly ushort[] timedStrengths = new ushort[TimedFlagBitCount];
    private readonly byte[] effectCounts = new byte[EffectKindCount];

    /// <summary>Gets the 16-entry timed spell remaining duration table (in game minutes).</summary>
    public ushort[] TimedDurations => timedDurations;
    /// <summary>Gets the 16-entry timed spell strength table.</summary>
    public ushort[] TimedStrengths => timedStrengths;
    /// <summary>Gets the 11-entry active status effect kind reference count table.</summary>
    public byte[] EffectCounts => effectCounts;

    /// <summary>Clears all player timed spell durations, strengths, and effect reference counts.</summary>
    public void Reset()
    {
        timedDurations.AsSpan().Clear();
        timedStrengths.AsSpan().Clear();
        effectCounts.AsSpan().Clear();
    }
}
