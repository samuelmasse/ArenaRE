namespace ArenaRE;

/// <summary>Persistent per-frame wall span lookup table and sprite scaler state.</summary>
public struct RasterSpanScratch
{
    /// <summary>Projected texture column table for near perspective-correct wall spans.</summary>
    public int[] NearTexColTable;
    /// <summary>Persisted starting depth across near wall faces when no column lands inside clip bounds.</summary>
    public short NearFirstDepth;
    /// <summary>Tracks whether the previous scaler call used packed sprite layout or was clobbered by deeper draws.</summary>
    public bool LastScalerStackPackedBpp;
}
