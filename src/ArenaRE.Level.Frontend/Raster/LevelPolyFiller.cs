namespace ArenaRE;

/// <summary>Subdivides steep-perspective quads and fills 2D convex textured, shaded, translucent, or solid polygons.</summary>
[Level]
public class LevelPolyFiller(LevelRasterState state, LevelPolyProjection projection)
{
    /// <summary>Transforms a world-space 4-corner quad to eye space and rasterizes it through subdivision and clipping.</summary>
    public DeferredPolyResult DrawWorldQuadPolygon(
        ClassicFramebuffer fb,
        in WorldQuad3D worldQuad,
        in CameraView3D camera,
        ReadOnlySpan<byte> texture64x64,
        in PolyDrawOptions options)
    {
        var eyeQuad = state.Buffers.EyeQuadScratch;
        var vis = projection.TransformQuadToEye(in worldQuad, in camera, eyeQuad);

        if (!vis.Visible)
            return new(true, false, 0, 0, false);

        state.Spans.LastScalerStackPackedBpp = true;
        return DrawDeferredPolygon(fb, eyeQuad, in camera, texture64x64, in options);
    }

    /// <summary>Draws an eye-space polygon with depth-ratio quad subdivision into four 8-vertex sub-polygons.</summary>
    public DeferredPolyResult DrawDeferredPolygon(
        ClassicFramebuffer fb,
        ReadOnlySpan<PolyVertex3D> eyeVerts,
        in CameraView3D camera,
        ReadOnlySpan<byte> texture64x64,
        in PolyDrawOptions options)
    {
        if (eyeVerts.Length < 3)
            return new(true, false, 0, 0, false);

        if (eyeVerts.Length != 4)
            return DispatchClipProjectAndFill(fb, eyeVerts, in camera, texture64x64, in options, false);

        FindQuadDepthRange(eyeVerts, out var minZ, out var maxZ);

        if (maxZ < 0)
            return new(true, false, 0, 0, false);

        if (minZ > 0 && (maxZ / minZ) < LevelRasterConstants.QuadDepthRatioThreshold)
            return DispatchClipProjectAndFill(fb, eyeVerts, in camera, texture64x64, in options, false);

        return DrawSubdividedQuad(fb, eyeVerts, in camera, texture64x64, in options);
    }

    /// <summary>Rasterizes a 2D convex polygon with 16.16 fixed-point edge walking and textured or solid spans.</summary>
    public PolyFillResult FillTexturedPolygon(
        ClassicFramebuffer fb,
        ReadOnlySpan<ProjectedPolyVertex> vertices,
        ReadOnlySpan<byte> texture64x64,
        in PolyDrawOptions options)
    {
        var vertCount = vertices.Length;

        if (vertCount < 3)
            return new(true, 0);

        var needsTexture = options.ShadingMode != PolyShadingMode.Solid
            && !(options.ShadingMode == PolyShadingMode.Translucent && !options.TransparentZero && texture64x64.IsEmpty);

        if (needsTexture && texture64x64.Length < LevelRasterConstants.TexturePixelCount)
            return new(false, 0);

        var topIdx = LevelPolyEdgeWalker.FindTopVertexIndex(vertices, out var minY);
        var edgeState = new PolyEdgeState
        {
            CurY = minY,
            VertsRemaining = vertCount + 1,
            Right = new() { VertIdx = topIdx },
            Left = new() { VertIdx = topIdx },
        };

        if (!LevelPolyEdgeWalker.WalkBackwardEdge(vertices, ref edgeState)
            || !LevelPolyEdgeWalker.WalkForwardEdge(vertices, ref edgeState))
            return new(false, 0);

        return RasterizeEdgeBands(fb.Pixels, vertices, texture64x64, in options, ref edgeState);
    }

    private PolyFillResult RasterizeEdgeBands(
        Span<byte> fbPixels,
        ReadOnlySpan<ProjectedPolyVertex> vertices,
        ReadOnlySpan<byte> texture64x64,
        in PolyDrawOptions options,
        ref PolyEdgeState edgeState)
    {
        var drawnScanlines = 0;

        while (edgeState.VertsRemaining > 0)
        {
            var rightSpan = edgeState.Right.EndY - edgeState.CurY;
            var leftSpan = edgeState.Left.EndY - edgeState.CurY;
            var bandRows = rightSpan <= leftSpan ? rightSpan : leftSpan;

            if (bandRows <= 0)
                break;

            var y = edgeState.CurY;
            edgeState.CurY += bandRows;

            if (!RasterizeBandRows(fbPixels, y, bandRows, texture64x64, in options, ref edgeState, ref drawnScanlines))
                return new(false, drawnScanlines);

            if (edgeState.Right.EndY == edgeState.CurY && !LevelPolyEdgeWalker.WalkBackwardEdge(vertices, ref edgeState))
                return new(false, drawnScanlines);

            if (edgeState.Left.EndY == edgeState.CurY && !LevelPolyEdgeWalker.WalkForwardEdge(vertices, ref edgeState))
                return new(false, drawnScanlines);
        }

        return new(true, drawnScanlines);
    }

    private bool RasterizeBandRows(
        Span<byte> fbPixels,
        int startY,
        int bandRows,
        ReadOnlySpan<byte> texture64x64,
        in PolyDrawOptions options,
        ref PolyEdgeState edgeState,
        ref int drawnScanlines)
    {
        var clipTop = state.Viewport.ClipTop;
        var clipBottom = state.Viewport.ClipBottom;

        for (var row = 0; row < bandRows; row++)
        {
            var y = startY + row;
            var xStart = (short)(edgeState.Right.XFixed >> 16);
            var xEnd = (short)(edgeState.Left.XFixed >> 16);
            var uStart = (ushort)(edgeState.Right.UFixed >> 16);
            var vStart = (ushort)(edgeState.Right.VFixed >> 16);
            var uEnd = (ushort)(edgeState.Left.UFixed >> 16);
            var vEnd = (ushort)(edgeState.Left.VFixed >> 16);

            if (xEnd >= xStart && y >= clipTop && y <= clipBottom)
            {
                if (!LevelPolyScanlineDrawer.DrawScanline(
                        fbPixels, in state.Viewport, y, xStart, xEnd, uStart, vStart, uEnd, vEnd, texture64x64, in options))
                    return false;

                drawnScanlines++;
            }

            LevelPolyEdgeWalker.StepEdgeSide(ref edgeState.Right);
            LevelPolyEdgeWalker.StepEdgeSide(ref edgeState.Left);
        }

        return true;
    }

    private DeferredPolyResult DrawSubdividedQuad(
        ClassicFramebuffer fb,
        ReadOnlySpan<PolyVertex3D> eyeVerts,
        in CameraView3D camera,
        ReadOnlySpan<byte> texture64x64,
        in PolyDrawOptions options)
    {
        var v0 = eyeVerts[0];
        var v1 = eyeVerts[1];
        var v2 = eyeVerts[2];
        var v3 = eyeVerts[3];
        var mid01 = LevelRasterMath.Midpoint(v0, v1);
        var mid12 = LevelRasterMath.Midpoint(v1, v2);
        var mid23 = LevelRasterMath.Midpoint(v2, v3);
        var mid30 = LevelRasterMath.Midpoint(v3, v0);
        var center = LevelRasterMath.Midpoint(mid01, mid23);
        var drawn = 0;
        var faulted = false;
        drawn += DrawSubdividedOctagon(fb, v0, mid01, center, mid30, in camera, texture64x64, in options, ref faulted);
        drawn += DrawSubdividedOctagon(fb, mid01, v1, mid12, center, in camera, texture64x64, in options, ref faulted);
        drawn += DrawSubdividedOctagon(fb, mid30, center, mid23, v3, in camera, texture64x64, in options, ref faulted);
        drawn += DrawSubdividedOctagon(fb, center, mid12, v2, mid23, in camera, texture64x64, in options, ref faulted);
        return new(false, true, 4, drawn, faulted);
    }

    private DeferredPolyResult DispatchClipProjectAndFill(
        ClassicFramebuffer fb,
        ReadOnlySpan<PolyVertex3D> eyeVerts,
        in CameraView3D camera,
        ReadOnlySpan<byte> texture64x64,
        in PolyDrawOptions options,
        bool subdivided)
    {
        var projected = state.Buffers.ProjectedScratch;
        var visible = projection.ClipAndProjectPolygon(eyeVerts, in camera, projected, out var projCount, out var faulted, true);

        if (!visible || projCount < 3)
            return new(false, subdivided, 1, 0, faulted);

        var fill = FillTexturedPolygon(fb, projected.AsSpan(0, projCount), texture64x64, in options);
        return new(false, subdivided, 1, fill.Succeeded ? 1 : 0, faulted || !fill.Succeeded);
    }

    private int DrawSubdividedOctagon(
        ClassicFramebuffer fb,
        PolyVertex3D a,
        PolyVertex3D b,
        PolyVertex3D c,
        PolyVertex3D d,
        in CameraView3D camera,
        ReadOnlySpan<byte> texture64x64,
        in PolyDrawOptions options,
        ref bool anyFaulted)
    {
        var subPoly = state.Buffers.SubPolyScratch;
        subPoly[0] = a;
        subPoly[1] = LevelRasterMath.Midpoint(a, b);
        subPoly[2] = b;
        subPoly[3] = LevelRasterMath.Midpoint(b, c);
        subPoly[4] = c;
        subPoly[5] = LevelRasterMath.Midpoint(c, d);
        subPoly[6] = d;
        subPoly[7] = LevelRasterMath.Midpoint(d, a);
        var projected = state.Buffers.ProjectedScratch;
        var visible = projection.ClipAndProjectPolygon(subPoly, in camera, projected, out var projCount, out var faulted, true);

        if (faulted)
            anyFaulted = true;

        if (!visible || projCount < 3)
            return 0;

        var fill = FillTexturedPolygon(fb, projected.AsSpan(0, projCount), texture64x64, in options);

        if (!fill.Succeeded)
            anyFaulted = true;

        return fill.Succeeded ? 1 : 0;
    }

    private static void FindQuadDepthRange(ReadOnlySpan<PolyVertex3D> eyeVerts, out short minZ, out short maxZ)
    {
        minZ = short.MaxValue;
        maxZ = short.MinValue;

        for (var i = 0; i < 4; i++)
        {
            var zBiased = (short)((ushort)eyeVerts[i].Z + (ushort)LevelRasterConstants.EyeSpaceZBias);

            if (zBiased < minZ)
                minZ = zBiased;

            if (zBiased > maxZ)
                maxZ = zBiased;
        }
    }
}
