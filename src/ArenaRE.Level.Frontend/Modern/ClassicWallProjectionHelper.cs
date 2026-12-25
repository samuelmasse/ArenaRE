namespace ArenaRE;

/// <summary>Classic near-plane wall clipping, left-edge near-span alignment, and endpoint wall shading helpers.</summary>
public static class ClassicWallProjectionHelper
{
    /// <summary>Clips and aligns a vertical wall quad using Classic integer rotation and near-plane rules.</summary>
    public static bool TryClipVerticalQuad(
        LevelRenderSnapshot snapshot, Vec2 camXZ, Vec2 sinCos, int headingSteps, bool isFullDaylight,
        ref float x0, ref float z0, ref float x1, ref float z1, ref float u0, ref float u1,
        out bool isNearSpan, out bool flipU)
    {
        isNearSpan = false;
        flipU = false;
        var camXi = (int)camXZ.X;
        var camZi = (int)camXZ.Y;
        var (rotX0, rotZ0) = snapshot.RotateXZ(headingSteps, (short)((int)x0 - camXi), (short)((int)z0 - camZi));
        var (rotX1, rotZ1) = snapshot.RotateXZ(headingSteps, (short)((int)x1 - camXi), (short)((int)z1 - camZi));
        var camZ0 = (short)(rotZ0 - LevelRenderConstants.NearPlaneBiasZ);
        var camZ1 = (short)(rotZ1 - LevelRenderConstants.NearPlaneBiasZ);

        if (camZ0 >= LevelRenderConstants.NearPlaneClipZ && camZ1 >= LevelRenderConstants.NearPlaneClipZ)
        {
            AlignUnclippedQuad(
                camXZ, sinCos, isFullDaylight, rotX0, rotZ0, camZ0, rotX1, rotZ1, camZ1,
                ref x0, ref z0, ref x1, ref z1, ref u0, ref u1, out isNearSpan, out flipU);
            return true;
        }

        if (camZ0 <= LevelRenderConstants.NearPlaneClipZ && camZ1 <= LevelRenderConstants.NearPlaneClipZ)
            return false;

        return TryClipNearPlaneQuad(
            camXZ, sinCos, isFullDaylight, rotX0, rotZ0, camZ0, rotX1, rotZ1, camZ1,
            ref x0, ref z0, ref x1, ref z1, ref u0, ref u1, out isNearSpan, out flipU);
    }

    /// <summary>Computes pure Classic per-endpoint wall shade rows over <paramref name="pointLights"/>.</summary>
    public static void ComputeWallEndpointShade(
        ReadOnlySpan<GpuPointLight> pointLights, Vec3i lightRange, int wx0, int wz0, int wx1, int wz1,
        Vec2 normalXZ, out int startRow, out int endRow)
    {
        var faceSide = normalXZ.Y < -0.5f ? 0 : normalXZ.X > 0.5f ? 1 : normalXZ.Y > 0.5f ? 2 : normalXZ.X < -0.5f ? 3 : -1;
        var isDiagonal = faceSide < 0;
        var midX = (ushort)((ushort)wx0 + (ushort)wx1) >> 1;
        var midZ = (ushort)((ushort)wz0 + (ushort)wz1) >> 1;
        var rowLimit = lightRange.X;
        var rowDark = lightRange.Y;
        var penalty = lightRange.Z;
        var best0 = rowLimit;
        var best1 = rowLimit;

        for (var i = 0; i < pointLights.Length; i++)
        {
            var l = pointLights[i];
            var lx = (int)MathF.Round(l.X);
            var lz = (int)MathF.Round(l.Z);
            var radius = (int)MathF.Round(l.Radius);
            var behind = LevelLightMath.IsPointBehindFace(lx, lz, midX, midZ, faceSide, isDiagonal);
            var r0 = ComputeFalloffRow(LevelLightMath.ApproxLightDistance(wx0, wz0, lx, lz), radius, rowLimit);
            var r1 = ComputeFalloffRow(LevelLightMath.ApproxLightDistance(wx1, wz1, lx, lz), radius, rowLimit);

            if (behind)
            {
                r0 += penalty;
                r1 += penalty;

                if (r0 >= rowLimit)
                    r0 = rowDark;

                if (r1 >= rowLimit)
                    r1 = rowDark;
            }

            if (r0 < best0)
                best0 = r0;

            if (r1 < best1)
                best1 = r1;
        }

        startRow = Math.Clamp(best0 >= rowLimit ? rowDark : best0, 0, LevelLightConstants.MaxShadeRow);
        endRow = Math.Clamp(best1 >= rowLimit ? rowDark : best1, 0, LevelLightConstants.MaxShadeRow);
    }

    private static void AlignUnclippedQuad(
        Vec2 camXZ, Vec2 sinCos, bool isFullDaylight, short rotX0, short rotZ0, short camZ0, short rotX1, short rotZ1, short camZ1,
        ref float x0, ref float z0, ref float x1, ref float z1, ref float u0, ref float u1,
        out bool isNearSpan, out bool flipU)
    {
        flipU = (long)rotX0 * rotZ1 > (long)rotX1 * rotZ0;
        var nearStartZ = flipU ? camZ1 : camZ0;
        isNearSpan = (ushort)nearStartZ <= LevelRenderConstants.NearSpanDepthThreshold;

        if (isNearSpan && !flipU && MathF.Abs(u0) < 0.01f && MathF.Abs(u1 - 64f) < 0.01f)
        {
            u0 = 0.75f;
            u1 = 63.99f;
        }

        float ex0 = rotX0;
        float ez0 = rotZ0;
        float ex1 = rotX1;
        float ez1 = rotZ1;

        if (isNearSpan && !isFullDaylight)
            ClipLeftOffscreenNearWall(ref ex0, ref ez0, ref ex1, ref ez1, ref u0, ref u1, flipU);

        UnrotateEdgeToWorld(camXZ, sinCos, ex0, ez0, ex1, ez1, out x0, out z0, out x1, out z1);
    }

    private static bool TryClipNearPlaneQuad(
        Vec2 camXZ, Vec2 sinCos, bool isFullDaylight, short rotX0, short rotZ0, short camZ0, short rotX1, short rotZ1, short camZ1,
        ref float x0, ref float z0, ref float x1, ref float z1, ref float u0, ref float u1,
        out bool isNearSpan, out bool flipU)
    {
        isNearSpan = false;
        flipU = false;
        var clipFirst = camZ0 <= LevelRenderConstants.NearPlaneClipZ;
        var camX0 = rotX0;
        var camX1 = rotX1;

        if (!LevelRenderMath.ClipWallEdgeToNearPlane(ref camX0, ref camZ0, ref camX1, ref camZ1, out var texUStart, out var texUSpan))
            return false;

        var rawZ0 = (short)(camZ0 + LevelRenderConstants.NearPlaneBiasZ);
        var rawZ1 = (short)(camZ1 + LevelRenderConstants.NearPlaneBiasZ);

        if (rawZ0 <= 0
            || rawZ1 <= 0
            || camX0 >= LevelRenderConstants.VertexMaxPosX
            || camX0 < LevelRenderConstants.VertexMinNegX
            || camX1 >= LevelRenderConstants.VertexMaxPosX
            || camX1 < LevelRenderConstants.VertexMinNegX)
            return false;

        var sx0 = (camX0 * LevelRenderConstants.ProjScaleX) / rawZ0;
        var sx1 = (camX1 * LevelRenderConstants.ProjScaleX) / rawZ1;

        if (sx0 == sx1)
            return false;

        flipU = sx0 > sx1;
        isNearSpan = (ushort)(flipU ? camZ1 : camZ0) <= LevelRenderConstants.NearSpanDepthThreshold;
        AdjustClippedWallU(rotZ0, rotZ1, texUStart, texUSpan, clipFirst, flipU, ref u0, ref u1);
        float cx0 = camX0;
        float cz0 = rawZ0;
        float cx1 = camX1;
        float cz1 = rawZ1;

        if (isNearSpan && !isFullDaylight)
            ClipLeftOffscreenNearWall(ref cx0, ref cz0, ref cx1, ref cz1, ref u0, ref u1, flipU);

        UnrotateEdgeToWorld(camXZ, sinCos, cx0, cz0, cx1, cz1, out x0, out z0, out x1, out z1);
        return true;
    }

    private static void AdjustClippedWallU(
        short rotZ0, short rotZ1, int texUStart, int texUSpan, bool clipFirst, bool flipU, ref float u0, ref float u1)
    {
        if (MathF.Abs(u0) < 0.01f && MathF.Abs(u1 - 64f) < 0.01f)
        {
            var uSpan = texUSpan / 64f;

            if (flipU)
            {
                u1 = 63.25f;
                u0 = 63.25f - uSpan;
            }
            else if (clipFirst)
            {
                u0 = (64f - uSpan) + 0.75f;
                u1 = 63.99f;
            }
            else
            {
                var uStart = texUStart / 64f;
                u0 = uStart + 0.75f;
                u1 = uSpan <= 64f ? MathF.Min(63.99f, uStart + uSpan + 0.25f) : uStart + uSpan + 0.25f;
            }

            return;
        }

        const float clipRotZ = LevelRenderConstants.NearPlaneBiasZ + LevelRenderConstants.NearPlaneClipZ;
        var denom = (float)(rotZ1 - rotZ0);
        var t = MathF.Abs(denom) > 0.001f ? Math.Clamp((clipRotZ - rotZ0) / denom, 0f, 1f) : 0f;

        if (clipFirst)
            u0 += (u1 - u0) * t;
        else u1 = u0 + (u1 - u0) * t;
    }

    private static void UnrotateEdgeToWorld(
        Vec2 camXZ, Vec2 sinCos, float ex0, float ez0, float ex1, float ez1,
        out float x0, out float z0, out float x1, out float z1)
    {
        var s = sinCos.X;
        var c = sinCos.Y;
        x0 = camXZ.X + ex0 * c + ez0 * s;
        z0 = camXZ.Y - ex0 * s + ez0 * c;
        x1 = camXZ.X + ex1 * c + ez1 * s;
        z1 = camXZ.Y - ex1 * s + ez1 * c;
    }

    private static void ClipLeftOffscreenNearWall(
        ref float ex0, ref float ez0, ref float ex1, ref float ez1, ref float u0, ref float u1, bool flipU)
    {
        const float leftPlaneK = LevelRenderConstants.ViewCenterX / (float)LevelRenderConstants.ProjScaleX;
        var f0 = ex0 + leftPlaneK * ez0;
        var f1 = ex1 + leftPlaneK * ez1;

        if (!flipU)
        {
            if (f0 < 0f && f1 > 0f)
            {
                var t = -f0 / (f1 - f0);
                ex0 += (ex1 - ex0) * t;
                ez0 += (ez1 - ez0) * t;
                u0 += (u1 - u0) * t;
            }
        }
        else if (f1 < 0f && f0 > 0f)
        {
            var t = -f1 / (f0 - f1);
            ex1 += (ex0 - ex1) * t;
            ez1 += (ez0 - ez1) * t;
            u1 += (u0 - u1) * t;
        }
    }

    private static int ComputeFalloffRow(int distance, int radius, int rowLimit)
    {
        var uDist = (ushort)Math.Clamp(distance, 0, ushort.MaxValue);
        var uRadius = (ushort)Math.Clamp(radius, 0, ushort.MaxValue);

        if (uDist > uRadius)
            return LevelLightConstants.DefaultLightRowFar;

        var halfRadius = uRadius >> 1;

        if (uDist < halfRadius)
            return 0;

        var step = halfRadius / 13;

        if (step <= 0)
            step = 1;

        var row = ((uDist - halfRadius) / step) + 1;
        return row >= rowLimit ? LevelLightConstants.DefaultLightRowFar : row;
    }
}
