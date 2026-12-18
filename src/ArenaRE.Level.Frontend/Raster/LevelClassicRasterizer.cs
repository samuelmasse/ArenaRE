namespace ArenaRE;

/// <summary>Facade coordinating classic 320x147 software polygon, wall-span, plane, and billboard sprite rasterization.</summary>
[Level]
public class LevelClassicRasterizer(
    LevelRasterState state,
    LevelPolyProjection projection,
    LevelPolyFiller polyFiller,
    LevelWallSpanRasterizer farWallSpans,
    LevelNearWallSpanRasterizer nearWallSpans,
    LevelPlaneRasterizer planes,
    LevelSpriteRasterizer sprites)
{
    /// <summary>Gets or sets the inclusive bottom viewport clip boundary.</summary>
    public int ClipBottom
    {
        get => state.Viewport.ClipBottom;
        set => state.Viewport.ClipBottom = Math.Clamp(value, 0, ClassicFramebuffer.Height - 1);
    }

    /// <summary>Gets or sets the active screen horizon Y scanline.</summary>
    public int HorizonY
    {
        get => state.Viewport.HorizonY;
        set => state.Viewport.HorizonY = Math.Clamp(value, 0, ClassicFramebuffer.Height - 1);
    }

    /// <summary>Sets the inclusive 3D viewport clip rectangle clamped to the 320x200 framebuffer.</summary>
    public void SetViewport(int left, int top, int right, int bottom)
    {
        state.Viewport.ClipLeft = Math.Clamp(left, 0, ClassicFramebuffer.Width - 1);
        state.Viewport.ClipTop = Math.Clamp(top, 0, ClassicFramebuffer.Height - 1);
        state.Viewport.ClipRight = Math.Clamp(right, state.Viewport.ClipLeft, ClassicFramebuffer.Width - 1);
        state.Viewport.ClipBottom = Math.Clamp(bottom, state.Viewport.ClipTop, ClassicFramebuffer.Height - 1);
        state.Spans.LastScalerStackPackedBpp = true;
    }

    /// <summary>Marks the sprite scaler layout state as clobbered after a wall-face or cap draw.</summary>
    public void NotifyScalerStackClobbered() => state.Spans.LastScalerStackPackedBpp = true;

    /// <summary>Loads the 512-entry Q15 sine and cosine lookup tables from loaded catalog data.</summary>
    public void LoadTrigTables(AppArenaContent content) => projection.LoadTrigTables(content);

    /// <summary>Computes the eye-behind-player offset along <paramref name="oppositeHeading"/>.</summary>
    public (short DeltaX, short DeltaZ) ComputeEyeBehindOffset(int oppositeHeading) =>
        projection.ComputeEyeBehindOffset(oppositeHeading);

    /// <summary>Rotates a 2D point by 0..511 heading angle using fixed-point trig tables.</summary>
    public (short X, short Z) RotateXZ(int angle, short x, short z) => projection.RotateXZ(angle, x, z);

    /// <summary>Rotates a hinged swinging door quad's free vertical edge around its hinge.</summary>
    public void SwingDoorQuad(ref WorldQuad3D quad, int openStep) => projection.SwingDoorQuad(ref quad, openStep);

    /// <summary>Transforms a world-space 4-corner quad to eye space and rasterizes it through subdivision and clipping.</summary>
    public DeferredPolyResult DrawWorldQuadPolygon(
        ClassicFramebuffer fb,
        in WorldQuad3D worldQuad,
        in CameraView3D camera,
        ReadOnlySpan<byte> texture64x64,
        in PolyDrawOptions options) =>
        polyFiller.DrawWorldQuadPolygon(fb, in worldQuad, in camera, texture64x64, in options);

    /// <summary>Fills a viewport-clipped axis-aligned rectangle with palette index <paramref name="color"/>.</summary>
    public void FillRect(ClassicFramebuffer fb, int x, int y, int width, int height, byte color) =>
        planes.FillRect(fb, x, y, width, height, color);

    /// <summary>Rasterizes a far wall face strip across screen columns with linear endpoint interpolation.</summary>
    public void DrawFarWallSpan(
        ClassicFramebuffer fb,
        ReadOnlySpan<byte> colMajorTexture,
        in WallSpanEndpoints span,
        LightTable? lightTable,
        bool fullDaylight,
        byte fogFillColor) =>
        farWallSpans.DrawFarWallSpan(fb, colMajorTexture, in span, lightTable, fullDaylight, fogFillColor);

    /// <summary>Rasterizes a near perspective-correct wall face span in 3D camera space.</summary>
    public void DrawNearWallSpan(
        ClassicFramebuffer fb,
        ReadOnlySpan<byte> colMajorTexture,
        in WallSpanEndpoints span,
        in CameraView3D camera,
        LightTable? lightTable,
        bool fullDaylight) =>
        nearWallSpans.DrawNearWallSpan(fb, colMajorTexture, in span, in camera, lightTable, fullDaylight);

    /// <summary>Rasterizes one horizontal floor or ceiling scanline with 64x64 UV wrapping and 8-segment shading.</summary>
    public void DrawPlaneScanline(
        ClassicFramebuffer fb,
        int screenY,
        ReadOnlySpan<byte> rowMajorTexture64x64,
        int uFixed16,
        int vFixed16,
        int duFixed16,
        int dvFixed16,
        ReadOnlySpan<int> ninePointShadeRows88,
        LightTable? lightTable,
        bool fullDaylight,
        bool isCeiling,
        byte darkFillColor,
        int nextRowStartShade88) =>
        planes.DrawPlaneScanline(
            fb,
            screenY,
            rowMajorTexture64x64,
            uFixed16,
            vFixed16,
            duFixed16,
            dvFixed16,
            ninePointShadeRows88,
            lightTable,
            fullDaylight,
            isCeiling,
            darkFillColor,
            nextRowStartShade88);

    /// <summary>Draws a scaled 8-bit billboard sprite with viewport clipping, shading, translucency, and puddle reflection.</summary>
    public void DrawScaledSprite(ClassicFramebuffer fb, ReadOnlySpan<byte> srcPixels, in SpriteBlitParams p) =>
        sprites.DrawScaledSprite(fb, srcPixels, in p);
}
