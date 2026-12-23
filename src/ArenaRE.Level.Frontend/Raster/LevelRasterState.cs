namespace ArenaRE;

/// <summary>Mutable viewport bounds, trig tables, and reusable scratch buffers for classic software rasterization.</summary>
[Level]
public class LevelRasterState
{
    /// <summary>Active viewport clipping bounds and horizon scanline.</summary>
    public RasterViewportBounds Viewport;
    /// <summary>Trig lookup tables and polygon clipping buffers.</summary>
    public RasterScratchBuffers Buffers;
    /// <summary>Near wall span lookup table and sprite scaler state.</summary>
    public RasterSpanScratch Spans;

    /// <summary>Initializes the default 320x147 viewport, scratch arrays, and fallback trig tables.</summary>
    public LevelRasterState()
    {
        Viewport = new()
        {
            ClipLeft = 0,
            ClipTop = 0,
            ClipRight = LevelRasterConstants.ViewportWidth - 1,
            ClipBottom = LevelRasterConstants.ViewportHeight - 1,
            HorizonY = LevelRasterConstants.ViewportHeight / 2,
            NearCullThreshold = LevelRasterConstants.DefaultNearCullThreshold,
        };
        Buffers = new()
        {
            SinTable = new short[LevelRasterConstants.TrigTableEntries],
            CosTable = new short[LevelRasterConstants.TrigTableEntries],
            ClipBufA = new ClipVertex3D[LevelRasterConstants.MaxClipVertices],
            ClipBufB = new ClipVertex3D[LevelRasterConstants.MaxClipVertices],
            EyeQuadScratch = new PolyVertex3D[4],
            SubPolyScratch = new PolyVertex3D[8],
            ProjectedScratch = new ProjectedPolyVertex[LevelRasterConstants.MaxClipVertices],
        };
        Spans = new()
        {
            NearTexColTable = new int[LevelRasterConstants.ViewportWidth + 80],
            NearFirstDepth = 0,
            LastScalerStackPackedBpp = true,
            LastMapFlatScalerStackPackedBpp = true,
        };
        BuildFallbackTrigTables();
    }

    /// <summary>Populates the 512-entry sine and cosine tables using analytic Q15 values.</summary>
    public void BuildFallbackTrigTables()
    {
        for (var i = 0; i < LevelRasterConstants.TrigTableEntries; i++)
        {
            var radians = i * (2.0 * Math.PI / LevelRasterConstants.TrigTableEntries);
            Buffers.SinTable[i] = (short)Math.Clamp((int)Math.Round(Math.Sin(radians) * 32768.0), short.MinValue, short.MaxValue);
            Buffers.CosTable[i] = (short)Math.Clamp((int)Math.Round(Math.Cos(radians) * 32768.0), short.MinValue, short.MaxValue);
        }
    }
}
