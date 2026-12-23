namespace ArenaRE;

/// <summary>Column-major transposed wall texture cache, door scratch buffer, and chasm animation state.</summary>
public struct LevelRenderTexCacheState
{
    /// <summary>Cached column-major 64x64 wall textures indexed by texture slot.</summary>
    public byte[][] ColMajorCache;
    /// <summary>Reference identity of the source row-major array cached in each slot.</summary>
    public byte[]?[] ColMajorSourceRef;
    /// <summary>Reusable 4,096-byte scratch buffer for shifted door textures.</summary>
    public byte[] DoorTexScratch;
    /// <summary>Last mapped 15-texture bank index used for fallback underside caps.</summary>
    public int LastMappedTexBank;
    /// <summary>Active floor chasm backdrop animation state (0 dry pit, 1 water, 2 lava).</summary>
    public byte FloorAnimState;
    /// <summary>Actual chasm backdrop kind drawn on the most recent frame (0 none/dry, 1 water, 2 lava).</summary>
    public byte LastBackdropChasmKind;
    /// <summary>Actual horizontal ceiling plane height used on the most recent frame (including frame-0 interior height).</summary>
    public short LastCeilingPlaneHeight;
    /// <summary>True when an indoor foggy floor rendered its horizontal plane with <c>NORMAL.LGT</c> before fog built.</summary>
    public bool LastFrameFloorUsedClearLightTable;
}
