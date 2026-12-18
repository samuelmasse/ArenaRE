namespace ArenaRE;

/// <summary>Pre-allocated trig tables and polygon clipping scratch buffers for allocation-free rasterization.</summary>
public struct RasterScratchBuffers
{
    /// <summary>512-entry Q15 sine lookup table.</summary>
    public short[] SinTable;
    /// <summary>512-entry Q15 cosine lookup table.</summary>
    public short[] CosTable;
    /// <summary>Primary homogeneous frustum clip buffer.</summary>
    public ClipVertex3D[] ClipBufA;
    /// <summary>Secondary homogeneous frustum clip buffer.</summary>
    public ClipVertex3D[] ClipBufB;
    /// <summary>Reusable 4-vertex eye-space quad buffer.</summary>
    public PolyVertex3D[] EyeQuadScratch;
    /// <summary>Reusable 8-vertex subdivided sub-polygon buffer.</summary>
    public PolyVertex3D[] SubPolyScratch;
    /// <summary>Reusable projected 2D vertex scratch buffer.</summary>
    public ProjectedPolyVertex[] ProjectedScratch;
}
