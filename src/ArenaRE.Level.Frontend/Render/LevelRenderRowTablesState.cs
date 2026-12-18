namespace ArenaRE;

/// <summary>Precomputed per-scanline floor and ceiling span endpoints plus scratch light buffer.</summary>
public struct LevelRenderRowTablesState
{
    /// <summary>Floor plane row UV span entries indexed from the horizon downward.</summary>
    public RowSpanEntry[] FloorRowTable;
    /// <summary>Ceiling plane row UV span entries indexed from the horizon upward.</summary>
    public RowSpanEntry[] CeilRowTable;
    /// <summary>Number of valid populated entries in <see cref="FloorRowTable"/>.</summary>
    public int ActiveFloorRowCount;
    /// <summary>Number of valid populated entries in <see cref="CeilRowTable"/>.</summary>
    public int ActiveCeilRowCount;
    /// <summary>Reusable 9-point horizontal scanline shade-row scratch array.</summary>
    public int[] RowLightsScratch;
}
