namespace ArenaRE;

/// <summary>Player timed-spell arrays, effect refcounts, and creature magic record ID allocator.</summary>
public class MagicPlayerTimers
{
    private readonly byte[] effectCounts = new byte[11];
    private readonly ushort[] timedDurations = new ushort[LevelMagicConstants.TimedFlagBitCount];
    private readonly ushort[] timedStrengths = new ushort[LevelMagicConstants.TimedFlagBitCount];
    private ushort nextCreatureRecordId = 1;

    /// <summary>Gets the 11-entry player per-kind active status effect refcounts.</summary>
    public byte[] EffectCounts => effectCounts;

    /// <summary>Gets the 16-entry player timed spell duration table in minutes.</summary>
    public ushort[] TimedDurations => timedDurations;

    /// <summary>Gets the 16-entry player timed spell strength table.</summary>
    public ushort[] TimedStrengths => timedStrengths;

    /// <summary>Allocates the next non-zero 16-bit creature magic record identifier.</summary>
    public ushort AllocateCreatureRecordId()
    {
        var id = nextCreatureRecordId++;

        if (nextCreatureRecordId == 0)
            nextCreatureRecordId = 1;

        return id;
    }
}
