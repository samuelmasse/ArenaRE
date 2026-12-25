namespace ArenaRE;

/// <summary>Exact Classic fixed-point billboard projection into 3D world quads for Modern + Classic UI frames.</summary>
public static class LevelVulkanClassicSpriteProjection
{
    private const float ViewportCenterX = LevelRenderConstants.ViewCenterX;
    private const float ViewportCenterY = LevelRenderConstants.DefaultHorizonY;

    /// <summary>Projects a map flat, loot pile, or static corpse using Classic fixed-point math and emits a 3D billboard.</summary>
    public static bool TryEmitFlat(
        GpuSpriteVertexBuffer dst, LevelRenderSnapshot snapshot, in SpriteBuildContext ctx,
        int wx, int wz, int relBaseY, int srcW, int srcH,
        bool isQuarterDepth, bool isDoubleScale, bool isPackedDfa, bool applyWideCull, bool allowRadialDepthPush,
        int clipBottom, float extraDepthPull, uint texId, uint flags)
    {
        if (!ctx.IsWithinDrawRings(wx, wz) || srcW <= 0 || srcH <= 0)
            return false;

        var heading = ((int)MathF.Round(ctx.Camera.HeadingSteps)) & 0x01FF;
        var (rotX, rotZ) = snapshot.RotateXZ(heading, (short)(wx - (int)ctx.Camera.CamX), (short)(wz - (int)ctx.Camera.CamZ));

        if (!TryProjectFlatRect(
                in ctx, rotX, rotZ, relBaseY, srcW, srcH, isQuarterDepth, isDoubleScale, isPackedDfa,
                applyWideCull, clipBottom, out var rect))
            return false;

        var depthPull = ComputeFlatDepthPull(
            in ctx, wx, wz, rotX, rotZ, rect.DstWidth, allowRadialDepthPush, extraDepthPull);
        return EmitScaledRect(
            dst, in ctx, (wx, wz), rotZ, rect, srcW, srcH, false, depthPull, false,
            new(int.MinValue, int.MaxValue), float.PositiveInfinity, texId, flags, out _);
    }

    /// <summary>Projects a framed creature, townsfolk, layered humanoid, effect, or projectile using Classic fixed-point math.</summary>
    public static bool TryEmitFramed(
        GpuSpriteVertexBuffer dst, LevelRenderSnapshot snapshot, in SpriteBuildContext ctx,
        int wx, int wz, int lateralShift, int relBaseY, int srcW, int srcH,
        bool isQuarterDepth, int scaleMod, bool applyActorHeightScale, int actorHeightScale,
        bool flipX, float depthPull, bool liftAboveFloor, uint texId, uint flags) =>
        TryEmitFramed(
            dst, snapshot, in ctx, wx, wz, lateralShift, relBaseY, srcW, srcH, isQuarterDepth, scaleMod,
            applyActorHeightScale, actorHeightScale, flipX, depthPull, liftAboveFloor, new(int.MinValue, int.MaxValue), texId, flags);

    /// <summary>Projects a framed sprite with an explicit horizontal screen clip interval <paramref name="clipXRange"/>.</summary>
    public static bool TryEmitFramed(
        GpuSpriteVertexBuffer dst, LevelRenderSnapshot snapshot, in SpriteBuildContext ctx,
        int wx, int wz, int lateralShift, int relBaseY, int srcW, int srcH,
        bool isQuarterDepth, int scaleMod, bool applyActorHeightScale, int actorHeightScale,
        bool flipX, float depthPull, bool liftAboveFloor, Vec2i clipXRange, uint texId, uint flags) =>
        TryEmitFramed(
            dst, snapshot, in ctx, wx, wz, lateralShift, relBaseY, srcW, srcH, isQuarterDepth, scaleMod,
            applyActorHeightScale, actorHeightScale, flipX, depthPull, liftAboveFloor, clipXRange,
            float.PositiveInfinity, texId, flags, out _);

    /// <summary>Projects a framed sprite with an explicit clip interval and maximum depth clamp, returning emitted Z.</summary>
    public static bool TryEmitFramed(
        GpuSpriteVertexBuffer dst, LevelRenderSnapshot snapshot, in SpriteBuildContext ctx,
        int wx, int wz, int lateralShift, int relBaseY, int srcW, int srcH,
        bool isQuarterDepth, int scaleMod, bool applyActorHeightScale, int actorHeightScale,
        bool flipX, float depthPull, bool liftAboveFloor, Vec2i clipXRange, float maxDepthZ,
        uint texId, uint flags, out float emittedZ)
    {
        emittedZ = 0f;

        if (!ctx.IsWithinDrawRings(wx, wz) || srcW <= 0 || srcH <= 0)
            return false;

        var heading = ((int)MathF.Round(ctx.Camera.HeadingSteps)) & 0x01FF;
        var (rotX, rotZ) = snapshot.RotateXZ(heading, (short)(wx - (int)ctx.Camera.CamX), (short)(wz - (int)ctx.Camera.CamZ));

        if (rotZ <= LevelRasterConstants.SpriteMinDepth)
            return false;

        var scaledH = scaleMod > 0 ? (srcH * scaleMod) >> 8 : srcH;

        if (applyActorHeightScale && actorHeightScale > 0)
            scaledH = (scaledH * actorHeightScale) >> 8;

        var scaledW = scaleMod > 0 ? (srcW * scaleMod) >> 8 : srcW;
        var topX = LevelRenderConstants.ViewCenterX + (((rotX + lateralShift) * LevelRenderConstants.ProjScaleX) / rotZ);
        var topY = LevelRenderConstants.DefaultHorizonY + (((relBaseY - scaledH) * LevelRenderConstants.ProjScaleY) / rotZ);
        var sizeDepth = isQuarterDepth ? rotZ >> 2 : rotZ;

        if (sizeDepth <= 0)
            return false;

        var dstWidth = (scaledW * LevelRenderConstants.ProjScaleX) / sizeDepth;
        var dstHeight = (scaledH * LevelRenderConstants.ProjScaleY) / sizeDepth;
        var screenX = topX - (dstWidth >> 1);
        const int clipRight = LevelRasterConstants.ViewportWidth - 1;
        const int clipBottom = LevelRasterConstants.ViewportHeight - 1;

        if (dstWidth <= 0 || dstHeight <= 0 || topY >= clipBottom || topY + dstHeight <= 0)
            return false;

        if (ctx.AllowClassicHorizontalCull && (screenX + dstWidth <= 0 || screenX - dstWidth >= clipRight))
            return false;

        return EmitScaledRect(
            dst, in ctx, (wx, wz), rotZ, new(screenX, topY, dstWidth, dstHeight),
            srcW, srcH, flipX, depthPull, liftAboveFloor, clipXRange, maxDepthZ, texId, flags, out emittedZ);
    }

    private static bool TryProjectFlatRect(
        in SpriteBuildContext ctx, short rotX, short rotZ, int relBaseY, int srcW, int srcH,
        bool isQuarterDepth, bool isDoubleScale, bool isPackedDfa, bool applyWideCull, int clipBottom,
        out ProjectedSpriteRect rect)
    {
        rect = default;

        if (rotZ <= LevelRasterConstants.SpriteMinDepth)
            return false;

        if (applyWideCull
            && ctx.AllowClassicHorizontalCull
            && Math.Abs(rotX) >= LevelRenderConstants.FlatWideCullX
            && rotZ < LevelRenderConstants.FlatWideCullZ)
            return false;

        var centerX = LevelRenderConstants.ViewCenterX + ((rotX * LevelRenderConstants.ProjScaleX) / rotZ);
        var baseY = LevelRenderConstants.DefaultHorizonY + ((relBaseY * LevelRenderConstants.ProjScaleY) / rotZ);
        const int clipRight = LevelRasterConstants.ViewportWidth - 1;

        if (ctx.AllowClassicHorizontalCull && isPackedDfa && centerX >= clipRight)
            return false;

        var sizeDepth = isQuarterDepth ? rotZ >> 2 : rotZ;

        if (sizeDepth <= 0)
            return false;

        var scaledW = isDoubleScale ? (srcW * 0x0200) >> 8 : srcW;
        var scaledH = isDoubleScale ? (srcH * 0x0200) >> 8 : srcH;
        var dstWidth = (scaledW * LevelRenderConstants.ProjScaleX) / sizeDepth;
        var dstHeight = (scaledH * LevelRenderConstants.ProjScaleY) / sizeDepth;

        if (dstWidth <= 0 || dstHeight <= 0)
            return false;

        var screenX = centerX - (dstWidth >> 1);
        var screenY = baseY - dstHeight;

        if (screenY >= clipBottom || screenY + dstHeight <= 0)
            return false;

        if (ctx.AllowClassicHorizontalCull
            && (screenX + dstWidth <= 0 || (!isPackedDfa && screenX - dstWidth >= clipRight)))
            return false;

        rect = new(screenX, screenY, dstWidth, dstHeight);
        return true;
    }

    private static float ComputeFlatDepthPull(
        in SpriteBuildContext ctx, int wx, int wz, short rotX, short rotZ,
        int dstWidth, bool allowRadialDepthPush, float extraDepthPull)
    {
        var relCol = (wx >> 7) - ctx.PlayerTile.X;
        var relRow = (wz >> 7) - ctx.PlayerTile.Y;

        if (allowRadialDepthPush
            && ((relCol != 0 && relRow != 0) || (relCol == 0 && relRow < 0))
            && Math.Abs(rotX) > rotZ * 0.85f
            && dstWidth > LevelRasterConstants.ViewportWidth)
        {
            var radialZ = MathF.Sqrt((float)rotX * rotX + (float)rotZ * rotZ);
            return rotZ - radialZ;
        }

        return extraDepthPull > 0f && dstWidth > 160 ? extraDepthPull : 0f;
    }

    private static bool EmitScaledRect(
        GpuSpriteVertexBuffer dst, in SpriteBuildContext ctx, Vec2 lightCenterXZ, int rotZ,
        ProjectedSpriteRect rect, int srcW, int srcH, bool flipX, float depthPull,
        bool liftAboveFloor, Vec2i clipXRange, float maxDepthZ, uint texId, uint flags, out float emittedZ)
    {
        emittedZ = 0f;
        var screenX = rect.ScreenX;
        var screenY = rect.ScreenY;
        var dstWidth = rect.DstWidth;
        var dstHeight = rect.DstHeight;
        var stepX88 = (srcW << 8) / dstWidth;
        var stepY88 = (srcH << 8) / dstHeight;

        if (stepX88 <= 4 || stepY88 <= 4)
            return false;

        if (!ClipTranslucentLeftEdge(in ctx, flags, stepX88, ref screenX, ref dstWidth))
            return false;

        var usedU = (dstWidth * stepX88) / 256f;
        var usedV = (dstHeight * stepY88) / 256f;
        var u0 = flipX ? srcW : 0f;
        var u1 = flipX ? MathF.Max(0f, srcW - usedU) : MathF.Min(srcW, usedU);

        if (!ClipHorizontalRange(clipXRange, ref screenX, ref dstWidth, ref u0, ref u1))
            return false;

        var z = MathF.Max(2.5f, rotZ - depthPull);
        var invProj = z / LevelRenderConstants.ProjScaleX;
        var midX = (screenX + dstWidth * 0.5f - ViewportCenterX) * invProj;
        var halfW = (dstWidth * 0.5f) * invProj;
        var topUp = ctx.EyeUp + (ViewportCenterY - screenY) * invProj;
        var botUp = ctx.EyeUp + (ViewportCenterY - (screenY + dstHeight)) * invProj;

        if (liftAboveFloor && botUp < 0.5f && ctx.EyeUp > 2f)
            LiftAboveFloor(ctx.EyeUp, ref z, ref midX, ref halfW, ref botUp, ref topUp);

        if (z > maxDepthZ && z > 2.5f)
        {
            var targetZ = MathF.Max(2.5f, maxDepthZ);
            var k = targetZ / z;
            z = targetZ;
            midX *= k;
            halfW *= k;
            botUp = ctx.EyeUp + (botUp - ctx.EyeUp) * k;
            topUp = ctx.EyeUp + (topUp - ctx.EyeUp) * k;
        }

        emittedZ = z;
        var quadCenterXZ = new Vec2(
            ctx.Camera.CamX + ctx.CamFwdXZ.X * z + ctx.CamRightXZ.X * midX,
            ctx.Camera.CamZ + ctx.CamFwdXZ.Y * z + ctx.CamRightXZ.Y * midX);
        dst.AddClassicProjectedBillboard(
            quadCenterXZ, lightCenterXZ, botUp, topUp, halfW,
            ctx.CamRightXZ, u0, u1, 0f, MathF.Min(srcH, usedV), texId, flags);
        return true;
    }

    private static bool ClipTranslucentLeftEdge(
        in SpriteBuildContext ctx, uint flags, int stepX88, ref int screenX, ref int dstWidth)
    {
        if ((flags & GpuSpriteVertex.FlagTranslucent) == 0u
            || !ctx.AllowClassicHorizontalCull
            || screenX >= 0
            || stepX88 >= 256)
            return true;

        var visW = screenX + dstWidth;

        if (visW <= 0)
            return false;

        screenX = 0;
        dstWidth = visW;
        return true;
    }

    private static bool ClipHorizontalRange(
        Vec2i clipXRange, ref int screenX, ref int dstWidth, ref float u0, ref float u1)
    {
        if (clipXRange.X <= screenX && clipXRange.Y >= screenX + dstWidth)
            return true;

        var left = Math.Max(screenX, clipXRange.X);
        var right = Math.Min(screenX + dstWidth, clipXRange.Y);

        if (right <= left)
            return false;

        var invW = 1f / dstWidth;
        var spanU = u1 - u0;
        u1 = u0 + spanU * ((right - screenX) * invW);
        u0 += spanU * ((left - screenX) * invW);
        screenX = left;
        dstWidth = right - left;
        return true;
    }

    private static void LiftAboveFloor(
        float eyeUp, ref float z, ref float midX, ref float halfW, ref float botUp, ref float topUp)
    {
        var minK = z > 2.5f ? MathF.Min(1f, 2.5f / z) : 1f;
        var k = Math.Clamp((eyeUp - 0.5f) / (eyeUp - botUp), MathF.Max(0.15f, minK), 1f);
        z *= k;
        midX *= k;
        halfW *= k;
        botUp = eyeUp + (botUp - eyeUp) * k;
        topUp = eyeUp + (topUp - eyeUp) * k;
    }
}
