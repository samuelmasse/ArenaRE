namespace ArenaRE;

/// <summary>Viewport dimensions, fixed-point thresholds, outcode masks, and dissolve tables for classic software rasterization.</summary>
public static class LevelRasterConstants
{
    /// <summary>Classic 3D viewport width in pixels.</summary>
    public const int ViewportWidth = 320;
    /// <summary>Classic 3D viewport height in pixels above the HUD bar.</summary>
    public const int ViewportHeight = 147;
    /// <summary>Indexed framebuffer row stride in bytes.</summary>
    public const int ScreenStride = 320;
    /// <summary>Standard square wall and floor texture dimension in pixels.</summary>
    public const int TextureDim = 64;
    /// <summary>Total texels in a 64x64 texture.</summary>
    public const int TexturePixelCount = TextureDim * TextureDim;
    /// <summary>Unsigned 16-bit wraparound step for stepping backward by one 64-byte texture column.</summary>
    public const ushort NegTextureDim = 65536 - TextureDim;
    /// <summary>Bitmask extracting the 64-byte row offset from 10.6 fixed-point V.</summary>
    public const ushort DefaultTextureVRowMask = 0xFFC0;
    /// <summary>Eye-space Z projection bias subtracted on world-to-eye transform and restored before clipping.</summary>
    public const short EyeSpaceZBias = 0x001E;
    /// <summary>Near-plane clipping depth for vertical wall faces.</summary>
    public const short NearPlaneClipZ = 0x0010;
    /// <summary>Minimum camera depth for billboard sprite projection.</summary>
    public const short SpriteMinDepth = 0x0014;
    /// <summary>Depth ratio threshold above which 4-vertex quads subdivide into four 8-vertex sub-polygons.</summary>
    public const int QuadDepthRatioThreshold = 2;
    /// <summary>Default 8.8 checkerboard lighting dither bias.</summary>
    public const int DitherBias88 = 0x0140;
    /// <summary>Maximum textured wall shading row before clamping.</summary>
    public const int WallMaxShadeRow = 13;
    /// <summary>Shade row threshold at which opaque wall columns use fast dark or fog fill.</summary>
    public const int DarkFillShadeRow = 13;
    /// <summary>Shade row threshold at which distant wall columns are skipped.</summary>
    public const int InvisibleShadeRow = 14;
    /// <summary>Primary puddle reflection sentinel palette index.</summary>
    public const byte ReflectPrimaryColor = 0x1E;
    /// <summary>Secondary puddle reflection sentinel palette index.</summary>
    public const byte ReflectSecondaryColor = 0x67;
    /// <summary>Number of Passwall or Create Wall dissolve mask frames.</summary>
    public const int DissolveFrameCount = 16;
    /// <summary>Default actor vertical height scale in 0.8 fixed point (200/256).</summary>
    public const int DefaultActorHeightScale = 200;
    /// <summary>Default eye-space near culling threshold for world quads.</summary>
    public const short DefaultNearCullThreshold = 10;
    /// <summary>Number of entries in the 512-angle sine and cosine lookup tables.</summary>
    public const int TrigTableEntries = 512;
    /// <summary>Maximum homogeneous frustum clipping passes.</summary>
    public const int ClipMaxPasses = 4;
    /// <summary>Initial top-vertex sentinel Y for polygon edge scanning.</summary>
    public const short PolyInitialMinY = 0x0500;
    /// <summary>Maximum vertices permitted in homogeneous clip scratch buffers.</summary>
    public const int MaxClipVertices = 64;

    /// <summary>View-frustum outcode bit for left of <c>x = -z</c>.</summary>
    public const byte OutcodeLeft = 0x01;
    /// <summary>View-frustum outcode bit for right of <c>x = z</c>.</summary>
    public const byte OutcodeRight = 0x02;
    /// <summary>View-frustum outcode bit for above <c>y = z</c>.</summary>
    public const byte OutcodeTop = 0x04;
    /// <summary>View-frustum outcode bit for below <c>y = -z</c>.</summary>
    public const byte OutcodeBottom = 0x08;
    /// <summary>View-frustum outcode bit for behind or on <c>z &lt;= 0</c>.</summary>
    public const byte OutcodeBehind = 0x80;

    /// <summary>Door style 0: hinged swinging door.</summary>
    public const int DoorStyleSwinging = 0;
    /// <summary>Door style 1: horizontal sliding door.</summary>
    public const int DoorStyleSliding = 1;
    /// <summary>Door style 2: vertical raising portcullis door.</summary>
    public const int DoorStyleRaising = 2;
    /// <summary>Door style 3: center-splitting double door.</summary>
    public const int DoorStyleSplitting = 3;

    /// <summary>Default 64x64 UV corners (U in 8.8 fixed point, V in 10.6 fixed point).</summary>
    public static readonly (short U, short V)[] DefaultQuadUvs =
    [
        (0x0000, 0x0000),
        (0x3FFF, 0x0000),
        (0x3FFF, 0x0FFF),
        (0x0000, 0x0FFF),
    ];

    /// <summary>4x4 ordered Bayer threshold matrix (0..15) for 16-frame temporary wall dissolve masking.</summary>
    public static readonly byte[] Bayer4x4Thresholds =
    [
        0, 8, 2, 10,
        12, 4, 14, 6,
        3, 11, 1, 9,
        15, 7, 13, 5,
    ];
}
