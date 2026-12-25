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
    /// <summary>Tracks whether the previous map-flat scaler call used packed sprite layout or was clobbered.</summary>
    public bool LastMapFlatScalerStackPackedBpp;
    /// <summary>Tracks whether an active full-screen subscreen relocated the indoor map plane blocks.</summary>
    public bool SubscreenRelocatedPlanes;
    /// <summary>Projected destination height of the most recently drawn billboard sprite surviving viewport culling.</summary>
    public ushort LastSpriteDstHeight;
    /// <summary>Whether any billboard sprite updated <see cref="LastSpriteDstHeight"/> during the current frame.</summary>
    public bool SpriteDstHeightUpdated;
    /// <summary>Column-major previous texture slot in the active EMS bank for negative starting wall V offsets.</summary>
    public byte[]? PrevWallColMajorTexture;
}
