namespace ArenaRE;

/// <summary>Zero-allocation 128x128 spatial cell bucket chains and per-cell sort scratch arrays.</summary>
public struct LevelRenderCellBucketState
{
    /// <summary>Head node index per 128x128 cell, or -1 when empty.</summary>
    public int[] CellHead;
    /// <summary>Cells whose head indices must be cleared on the next frame.</summary>
    public int[] DirtyCells;
    /// <summary>Preallocated pool of spatial cell Ent linked-list nodes.</summary>
    public CellEntNode[] CellNodes;
    /// <summary>Reusable per-cell draw-order sorting workspace.</summary>
    public CellEntNode[] CellSortScratch;
    /// <summary>Per-cell flags marking whether a static map flat Ent occupies that cell.</summary>
    public bool[] CellHasFlatEnt;
    /// <summary>Cells whose flat occupancy flag must be cleared on the next frame.</summary>
    public int[] DirtyFlatFlags;
    /// <summary>Active node and dirty-list counts for the current frame.</summary>
    public LevelRenderBucketCounts Counts;
}
