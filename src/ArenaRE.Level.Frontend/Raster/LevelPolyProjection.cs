namespace ArenaRE;

/// <summary>Fixed-point trig table rotation, eye-space world quad transforms, and homogeneous polygon clipping.</summary>
[Level]
public class LevelPolyProjection(LevelRasterState state)
{
    /// <summary>Loads the 512-entry Q15 sine and cosine lookup tables from loaded catalog data.</summary>
    public void LoadTrigTables(AppArenaContent content)
    {
        if (!content.IsLoaded)
        {
            state.BuildFallbackTrigTables();
            return;
        }

        var trig = content.Catalog.TrigTables;
        var sinTable = state.Buffers.SinTable;
        var cosTable = state.Buffers.CosTable;

        for (var i = 0; i < LevelRasterConstants.TrigTableEntries; i++)
        {
            sinTable[i] = (uint)i < (uint)trig.Sine.Length ? trig.Sine[i] : (short)0;
            cosTable[i] = (uint)i < (uint)trig.Cosine.Length ? trig.Cosine[i] : (short)0;
        }
    }

    /// <summary>Computes the eye-behind-player offset along <paramref name="oppositeHeading"/>.</summary>
    public (short DeltaX, short DeltaZ) ComputeEyeBehindOffset(int oppositeHeading)
    {
        var idx = oppositeHeading & 0x1FF;
        var dx = (short)((uint)(0x001E * state.Buffers.SinTable[idx]) >> 16);
        var dz = (short)((uint)(0x001E * state.Buffers.CosTable[idx]) >> 16);
        return (dx, dz);
    }

    /// <summary>Rotates a 2D point by 0..511 heading angle using classic fixed-point trig tables.</summary>
    public (short X, short Z) RotateXZ(int angle, short x, short z)
    {
        var idx = angle & 0x1FF;
        var s = state.Buffers.SinTable[idx];
        var c = state.Buffers.CosTable[idx];
        var x2 = (short)(x << 1);
        var z2 = (short)(z << 1);
        var negS = s == short.MinValue ? short.MaxValue : (short)-s;
        var rx = (short)(((x2 * c) >> 16) + ((z2 * negS) >> 16));
        var rz = (short)(((z2 * c) >> 16) + ((x2 * s) >> 16));
        return (rx, rz);
    }

    /// <summary>Rotates a hinged swinging door quad's free vertical edge around its hinge.</summary>
    public void SwingDoorQuad(ref WorldQuad3D quad, int openStep)
    {
        var angle = ((openStep + 1) << 4) & 0x1FF;
        var hingeX = quad.V0.X;
        var hingeZ = quad.V0.Z;
        var relX = (short)((ushort)quad.V1.X - (ushort)hingeX);
        var relZ = (short)((ushort)quad.V1.Z - (ushort)hingeZ);
        var (rotX, rotZ) = RotateXZ(angle, relX, relZ);
        var swungX = (short)((ushort)hingeX + (ushort)rotX);
        var swungZ = (short)((ushort)hingeZ + (ushort)rotZ);
        quad = new(
            quad.V0,
            new(swungX, quad.V1.Y, swungZ),
            new(swungX, quad.V2.Y, swungZ),
            quad.V3);
    }

    /// <summary>Transforms a 4-corner world quad to eye space, assigns default UVs, and tests near visibility.</summary>
    public QuadVisibilityResult TransformQuadToEye(
        in WorldQuad3D worldQuad,
        in CameraView3D camera,
        Span<PolyVertex3D> eyeQuadOut)
    {
        if (eyeQuadOut.Length < 4)
            throw new ArgumentException("Eye quad output span must hold at least 4 vertices.", nameof(eyeQuadOut));

        var visible = false;
        ushort combinedDiff = 0;
        var nearCullThreshold = state.Viewport.NearCullThreshold;

        for (var i = 0; i < 4; i++)
        {
            var corner = i switch
            {
                0 => worldQuad.V0,
                1 => worldQuad.V1,
                2 => worldQuad.V2,
                _ => worldQuad.V3,
            };

            var relX = (short)((ushort)corner.X - (ushort)camera.X);
            var relZ = (short)((ushort)corner.Z - (ushort)camera.Z);
            var (rotX, rotZ) = RotateXZ(camera.Heading, relX, relZ);
            var eyeY = (short)((ushort)corner.Y + (ushort)camera.EyeHeight);
            var eyeZ = (short)((ushort)rotZ - (ushort)LevelRasterConstants.EyeSpaceZBias);
            var diff = (ushort)((ushort)eyeZ - (ushort)nearCullThreshold);
            combinedDiff |= diff;

            if ((short)diff >= 0)
                visible = true;

            var (u, v) = LevelRasterConstants.DefaultQuadUvs[i];
            eyeQuadOut[i] = new(rotX, eyeY, eyeZ, u, v);
        }

        return new(visible, combinedDiff);
    }

    /// <summary>Clips eye-space polygon vertices against frustum planes and projects survivors into 2D screen coordinates.</summary>
    public bool ClipAndProjectPolygon(
        ReadOnlySpan<PolyVertex3D> eyeVerts,
        in CameraView3D camera,
        Span<ProjectedPolyVertex> projectedOut,
        out int projectedCount,
        out bool divisionFaulted,
        bool saturateOnOverflow)
    {
        projectedCount = 0;
        divisionFaulted = false;
        var srcCount = eyeVerts.Length;

        if (srcCount < 3 || srcCount > LevelRasterConstants.MaxClipVertices)
            return false;

        var halfX = ((state.Viewport.ClipRight - state.Viewport.ClipLeft + 1) >> 1) - 1;
        var halfY = ((state.Viewport.ClipBottom - state.Viewport.ClipTop + 1) >> 1) - 1;

        if (halfX <= 0 || halfY <= 0)
            return false;

        if (!BuildInitialClipVertices(eyeVerts, in camera, halfX, halfY, out var orOutcodes, out var andOutcodes, out divisionFaulted))
            return false;

        if (andOutcodes != 0)
            return false;

        var curBuf = state.Buffers.ClipBufA;
        var nextBuf = state.Buffers.ClipBufB;
        var curCount = srcCount;

        if (!RunFrustumClipPasses(ref curBuf, ref nextBuf, ref curCount, ref orOutcodes, saturateOnOverflow, out divisionFaulted))
            return false;

        if (curCount < 3 || curCount > projectedOut.Length)
            return false;

        return ProjectClipVertices(
            curBuf.AsSpan(0, curCount), in camera, halfX, halfY, projectedOut, out projectedCount, out divisionFaulted);
    }

    private bool BuildInitialClipVertices(
        ReadOnlySpan<PolyVertex3D> eyeVerts,
        in CameraView3D camera,
        int halfX,
        int halfY,
        out byte orOutcodes,
        out byte andOutcodes,
        out bool divisionFaulted)
    {
        orOutcodes = 0x00;
        andOutcodes = 0xFF;
        divisionFaulted = false;
        var clipBufA = state.Buffers.ClipBufA;

        for (var i = 0; i < eyeVerts.Length; i++)
        {
            var v = eyeVerts[i];

            if (!LevelRasterMath.TrySignedDiv16(v.X * camera.ProjScaleX, (short)halfX, out var scaledX)
                || !LevelRasterMath.TrySignedDiv16(v.Y * camera.ProjScaleY, (short)halfY, out var scaledY))
            {
                divisionFaulted = true;
                return false;
            }

            var biasedZ = (short)((ushort)v.Z + (ushort)LevelRasterConstants.EyeSpaceZBias);
            var outcode = LevelRasterMath.ComputeViewOutcode(scaledX, scaledY, biasedZ);
            clipBufA[i] = new(scaledX, scaledY, biasedZ, outcode, v.U, v.V);
            orOutcodes |= outcode;
            andOutcodes &= outcode;
        }

        return true;
    }

    private static bool RunFrustumClipPasses(
        ref ClipVertex3D[] curBuf,
        ref ClipVertex3D[] nextBuf,
        ref int curCount,
        ref byte orOutcodes,
        bool saturateOnOverflow,
        out bool divisionFaulted)
    {
        divisionFaulted = false;

        for (var pass = 0; pass < LevelRasterConstants.ClipMaxPasses && orOutcodes != 0; pass++)
        {
            if (!TryClipPlane(
                    LevelRasterConstants.OutcodeTop,
                    ref curBuf,
                    ref nextBuf,
                    ref curCount,
                    ref orOutcodes,
                    saturateOnOverflow,
                    out divisionFaulted)
                || !TryClipPlane(
                    LevelRasterConstants.OutcodeBottom,
                    ref curBuf,
                    ref nextBuf,
                    ref curCount,
                    ref orOutcodes,
                    saturateOnOverflow,
                    out divisionFaulted)
                || !TryClipPlane(
                    LevelRasterConstants.OutcodeRight,
                    ref curBuf,
                    ref nextBuf,
                    ref curCount,
                    ref orOutcodes,
                    saturateOnOverflow,
                    out divisionFaulted)
                || !TryClipPlane(
                    LevelRasterConstants.OutcodeLeft,
                    ref curBuf,
                    ref nextBuf,
                    ref curCount,
                    ref orOutcodes,
                    saturateOnOverflow,
                    out divisionFaulted))
                return false;
        }

        return orOutcodes == 0;
    }

    private static bool TryClipPlane(
        byte planeMask,
        ref ClipVertex3D[] curBuf,
        ref ClipVertex3D[] nextBuf,
        ref int curCount,
        ref byte orOutcodes,
        bool saturateOnOverflow,
        out bool divisionFaulted)
    {
        divisionFaulted = false;

        if ((orOutcodes & planeMask) == 0)
            return true;

        if (!LevelRasterMath.ClipPolygonAgainstPlane(
                curBuf.AsSpan(0, curCount),
                nextBuf,
                planeMask,
                out curCount,
                out orOutcodes,
                out var andOutcodes,
                saturateOnOverflow))
        {
            divisionFaulted = true;
            return false;
        }

        (curBuf, nextBuf) = (nextBuf, curBuf);
        return curCount >= 3 && andOutcodes == 0;
    }

    private static bool ProjectClipVertices(
        ReadOnlySpan<ClipVertex3D> curBuf,
        in CameraView3D camera,
        int halfX,
        int halfY,
        Span<ProjectedPolyVertex> projectedOut,
        out int projectedCount,
        out bool divisionFaulted)
    {
        projectedCount = 0;
        divisionFaulted = false;

        for (var i = 0; i < curBuf.Length; i++)
        {
            var cv = curBuf[i];

            if (cv.Z <= 0
                || !LevelRasterMath.TrySignedDiv16(cv.X * halfX, cv.Z, out var projX)
                || !LevelRasterMath.TrySignedDiv16(cv.Y * halfY, cv.Z, out var projY))
            {
                divisionFaulted = true;
                return false;
            }

            var sx = (short)((ushort)projX + (ushort)camera.ViewCenterX);
            var sy = (short)((ushort)projY + (ushort)camera.ViewCenterY);
            projectedOut[i] = new(sx, sy, cv.U, cv.V);
        }

        projectedCount = curBuf.Length;
        return true;
    }
}
