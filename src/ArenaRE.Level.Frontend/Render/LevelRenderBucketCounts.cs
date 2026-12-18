namespace ArenaRE;

/// <summary>Active node and dirty-list counts for per-frame 128x128 spatial cell Ent bucketing.</summary>
public struct LevelRenderBucketCounts
{
    /// <summary>Number of occupied cells recorded in the dirty cell list.</summary>
    public int DirtyCellCount;
    /// <summary>Number of cells marked with non-effect flat Ents in the dirty flat flag list.</summary>
    public int DirtyFlatFlagCount;
    /// <summary>Total allocated spatial cell Ent nodes this frame.</summary>
    public int CellNodeCount;
}
