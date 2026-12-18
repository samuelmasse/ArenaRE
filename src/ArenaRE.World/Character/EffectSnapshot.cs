namespace ArenaRE;

/// <summary>Baseline attributes and vitals snapshotted when a timed effect begins, used for Phase B restoration.</summary>
public class EffectSnapshot
{
    private readonly byte[] baseAttrSnapshots = new byte[WorldPlayer.AttributeCount];
    private ushort hp;
    private ushort sp;
    private ushort fatigue;

    /// <summary>Gets the 8 base attribute 256-scale snapshots captured when the effect began.</summary>
    public byte[] BaseAttrSnapshots => baseAttrSnapshots;

    /// <summary>Gets a reference to the snapshotted hit points when the effect started.</summary>
    public ref ushort Hp => ref hp;
    /// <summary>Gets a reference to the snapshotted spell points when the effect started.</summary>
    public ref ushort Sp => ref sp;
    /// <summary>Gets a reference to the snapshotted fatigue word when the effect started.</summary>
    public ref ushort Fatigue => ref fatigue;

    /// <summary>Clears all snapshotted attributes and vitals.</summary>
    public void Clear()
    {
        baseAttrSnapshots.AsSpan().Clear();
        hp = 0;
        sp = 0;
        fatigue = 0;
    }
}
