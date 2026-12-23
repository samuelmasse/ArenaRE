namespace ArenaRE;

/// <summary>Shared level-scoped workspace buffers, row tables, spatial buckets, and pick records for 3D rendering.</summary>
[Level]
public class LevelRenderState
{
    /// <summary>Per-frame camera pose, world metrics, and active lighting state.</summary>
    public LevelRenderFrameContext Frame;
    /// <summary>Precomputed floor and ceiling row span tables and scratch light buffer.</summary>
    public LevelRenderRowTablesState Rows;
    /// <summary>Spatial 128x128 cell Ent bucket chains and per-cell sort workspace.</summary>
    public LevelRenderCellBucketState Buckets;
    /// <summary>Per-column occlusion depth buffer and captured pick hit lists.</summary>
    public LevelRenderPickState Picks;
    /// <summary>Column-major wall texture transpose cache, door scratch, and chasm animation state.</summary>
    public LevelRenderTexCacheState TexCache;
    /// <summary>Level transition tracking, effect tick accumulators, and dynamic projectile light handles.</summary>
    public LevelRenderLevelSyncState Sync;
    /// <summary>Active temporary wall dissolve slots and deferred effect flat disposals.</summary>
    public LevelRenderTempWallState TempWalls;
    /// <summary>Solid MAP1 wall cells whose horizontal top caps were drawn on the current frame.</summary>
    public List<ClassicSolidCapRecord> ClassicSolidCaps;

    /// <summary>Initializes all preallocated rendering workspaces for zero-allocation frame rendering.</summary>
    public LevelRenderState(WorldSession session)
    {
        Rows = new()
        {
            FloorRowTable = new RowSpanEntry[LevelRenderConstants.ViewportHeight + 8],
            CeilRowTable = new RowSpanEntry[LevelRenderConstants.ViewportHeight + 8],
            RowLightsScratch = new int[9],
            LastCeilingTopRowLights = session.State.Carryover.Render.GetLastCeilingTopRowLights(),
            LastFloorRowEndShade88 = -1,
        };
        Buckets = new()
        {
            CellHead = CreateEmptyCellHeads(),
            DirtyCells = new int[LevelRenderConstants.MaxCellEntNodes],
            CellNodes = new CellEntNode[LevelRenderConstants.MaxCellEntNodes],
            CellSortScratch = new CellEntNode[LevelRenderConstants.MaxEntsPerCellSort],
            CellHasFlatEnt = new bool[LevelVoxelGrid.GridCells],
            DirtyFlatFlags = new int[LevelRenderConstants.MaxCellEntNodes],
        };
        Picks = new()
        {
            ZBuffer = new int[LevelRenderConstants.ViewportWidth],
            WallPickHits = new Classic3DPickHit[LevelRenderConstants.MaxWallPickHits],
            SpritePickHits = new Classic3DPickHit[LevelRenderConstants.MaxSpritePickHits],
        };
        TexCache = new()
        {
            ColMajorCache = CreateColMajorCache(),
            ColMajorSourceRef = new byte[LevelRenderConstants.MaxTextureCacheSlots][],
            DoorTexScratch = new byte[LevelRasterConstants.TexturePixelCount],
            FloorAnimState = 1,
        };
        Sync = new()
        {
            LastSyncedPitTicks = -1,
            ProjectileLightSlots = CreateInvalidLightSlots(),
        };
        TempWalls = new()
        {
            TempWalls = new TempWallEntry[LevelRenderConstants.MaxTempWallAnims],
            PendingEffectRemovals = new EntMutIdx[64],
            LeakedShades = [],
        };
        ClassicSolidCaps = [];
    }

    private static byte[][] CreateColMajorCache()
    {
        var arr = new byte[LevelRenderConstants.MaxTextureCacheSlots][];

        for (var i = 0; i < arr.Length; i++)
            arr[i] = new byte[LevelRasterConstants.TexturePixelCount];

        return arr;
    }

    private static int[] CreateEmptyCellHeads()
    {
        var heads = new int[LevelVoxelGrid.GridCells];
        heads.AsSpan().Fill(-1);
        return heads;
    }

    private static int[] CreateInvalidLightSlots()
    {
        var slots = new int[LevelLightConstants.MaxMovingLightSlots];
        slots.AsSpan().Fill(-1);
        return slots;
    }
}
