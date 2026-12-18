namespace ArenaRE;

/// <summary>Constants for classic 320x147 concentric-ring 3D rendering, projection, picking, and chasm backdrops.</summary>
public static class LevelRenderConstants
{
    /// <summary>3D viewport width in pixels.</summary>
    public const int ViewportWidth = LevelRasterConstants.ViewportWidth;
    /// <summary>3D viewport height in pixels (rows 0..146 inclusive).</summary>
    public const int ViewportHeight = LevelRasterConstants.ViewportHeight;
    /// <summary>Unsigned 16-bit wraparound negative viewport width for slanted diagonal shake blits.</summary>
    public const ushort NegViewportWidth = 65536 - ViewportWidth;
    /// <summary>Minimum concentric-ring detail slider radius.</summary>
    public const int MinDetailRings = 6;
    /// <summary>Maximum concentric-ring detail slider radius.</summary>
    public const int MaxDetailRings = 26;
    /// <summary>Default concentric-ring draw reach.</summary>
    public const int DefaultDetailRings = 10;
    /// <summary>Maximum concurrent temporary Passwall or Create Wall dissolve animation slots.</summary>
    public const int MaxTempWallAnims = 32;
    /// <summary>Horizontal screen projection center.</summary>
    public const short ViewCenterX = 159;
    /// <summary>Default vertical horizon scanline.</summary>
    public const short DefaultHorizonY = 73;
    /// <summary>Horizontal perspective projection focal scale.</summary>
    public const short ProjScaleX = 160;
    /// <summary>Vertical perspective projection focal scale.</summary>
    public const short ProjScaleY = 160;
    /// <summary>Eye-space Z projection bias.</summary>
    public const short NearPlaneBiasZ = LevelRasterConstants.EyeSpaceZBias;
    /// <summary>Near-plane wall clip depth threshold.</summary>
    public const short NearPlaneClipZ = 2;
    /// <summary>Minimum absolute X magnitude after near-plane wall clipping.</summary>
    public const short NearClipMinAbsX = 0x0023;
    /// <summary>Maximum positive camera-space X permitted for projected wall vertices.</summary>
    public const short VertexMaxPosX = 0x0DAC;
    /// <summary>Minimum negative camera-space X permitted for projected wall vertices.</summary>
    public const short VertexMinNegX = -3500;
    /// <summary>Near-depth vertex horizontal clamp threshold.</summary>
    public const short VertexNearClampX = 0x001E;
    /// <summary>Depth threshold selecting near perspective-correct wall span rendering.</summary>
    public const int NearSpanDepthThreshold = 0x01F4;
    /// <summary>Chasm drop-off wall top Y elevation.</summary>
    public const short ChasmTopY = -2;
    /// <summary>Chasm drop-off wall bottom Y elevation.</summary>
    public const short ChasmBottomY = 98;
    /// <summary>Height in world units of each upper-story multi-tier wall band.</summary>
    public const int UpperTierHeight = 99;
    /// <summary>Half-height of the dark indoor horizon band skipped by floor and ceiling plane rows.</summary>
    public const int HorizonBandSkipRows = 8;
    /// <summary>Wide horizontal distance threshold for early flat sprite culling.</summary>
    public const int FlatWideCullX = 0x0BB8;
    /// <summary>Depth threshold paired with <see cref="FlatWideCullX"/> for early flat sprite culling.</summary>
    public const int FlatWideCullZ = 0x01F4;
    /// <summary>Default 0.8 fixed-point vertical height scale for actor sprites.</summary>
    public const int DefaultActorHeightScale = 0x00C8;
    /// <summary>Maximum slots in the column-major wall texture transpose cache.</summary>
    public const int MaxTextureCacheSlots = 128;
    /// <summary>Maximum spatial cell Ent nodes bucketed per frame.</summary>
    public const int MaxCellEntNodes = 2048;
    /// <summary>Maximum Ent nodes sorted within a single map cell.</summary>
    public const int MaxEntsPerCellSort = 64;
    /// <summary>Maximum wall and door pick records captured per frame.</summary>
    public const int MaxWallPickHits = 2048;
    /// <summary>Maximum sprite pick records captured per frame.</summary>
    public const int MaxSpritePickHits = 1024;
    /// <summary>Maximum shade fade step for temporary dissolve walls.</summary>
    public const int TempWallMaxFadeStep = 13;
    /// <summary>Chasm backdrop kind for animated water.</summary>
    public const byte ChasmWaterKind = 2;
    /// <summary>Chasm backdrop kind for animated lava.</summary>
    public const byte ChasmLavaKind = 3;
    /// <summary>Number of 64x64 textures packed per classic texture bank.</summary>
    public const int TexturesPerEmsBank = 15;
    /// <summary>Fixed PIT tick interval in seconds.</summary>
    public const double SecondsPerPitTick = 1.0 / 18.2065;
}
