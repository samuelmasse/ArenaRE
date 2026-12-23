namespace ArenaRE;

/// <summary>Shared camera-space projection parameters for Modern Vulkan sky quads and 3D celestial bodies.</summary>
public readonly record struct SkyPlaneContext(
    float CamX,
    float CamZ,
    float EyeUp,
    float SinH,
    float CosH,
    Vec2 CamRight,
    Vec2 CamFwd,
    Vec3 CamUp3,
    Vec3 CamFwd3,
    float MinVisPx,
    float MaxVisPx);

/// <summary>Projects and emits outdoor sun, Masser/Secunda moons, and dark-sky star clusters onto the Modern sky sphere.</summary>
[Level]
public class LevelVulkanCelestialBuilder(
    WorldSession session,
    LevelSkyState skyState,
    LevelSkyEffectState skyEffects,
    LevelVulkanAssets assets)
{
    private const float SkyRadius = 5000f;
    private const float HeadingToRadians = (float)(2.0 * Math.PI / 512.0);
    private const float MinCamDepth = 0.05f;

    /// <summary>Emits clear-weather stars, sun, and both moons into <paramref name="dst"/>.</summary>
    public void EmitCelestials(GpuSpriteVertexBuffer dst, in SkyPlaneContext ctx)
    {
        var skyTime = Math.Clamp(session.Clock.SkyTime, 0, 1023);

        if (skyState.Celestials.StarFieldBuilt)
            EmitStars(dst, in ctx, skyTime);

        if (skyTime >= LevelSkyConstants.SunriseSkyTime && skyTime < LevelSkyConstants.SunsetSkyTime)
            EmitSun(dst, in ctx, skyTime);

        EmitMoon(
            dst, in ctx, skyTime, LevelSkyConstants.Moon1SphereY, LevelSkyConstants.Moon1SphereZ,
            LevelSkyConstants.Moon1Latitude, in skyState.Moons.Moon1);
        EmitMoon(
            dst, in ctx, skyTime, LevelSkyConstants.Moon2SphereY, LevelSkyConstants.Moon2SphereZ,
            LevelSkyConstants.Moon2Latitude, in skyState.Moons.Moon2);
    }

    private void EmitStars(GpuSpriteVertexBuffer dst, in SkyPlaneContext ctx, int skyTime)
    {
        var starField = skyEffects.Stars.StarField;
        var clusters = skyEffects.Stars.StarClusters;

        for (var i = 0; i < LevelSkyConstants.StarFieldCount; i++)
        {
            ref readonly var entry = ref starField[i];

            if (!TryProjectCelestialDir(
                    in ctx, (short)entry.X, (short)entry.Y, (short)entry.Z, skyTime, skyState.Geo.MoonLatitudeOffset,
                    out var dir, out var camDepth, out var equivSkyRow))
                continue;

            if (entry.ClusterCount == 0)
            {
                if (equivSkyRow >= LevelRenderConstants.DefaultHorizonY || !IsSkyRowDark(equivSkyRow))
                    continue;

                var imgIdx = entry.ClusterOrImageIndex;
                var img = (uint)imgIdx < (uint)skyState.Celestials.StarImages.Length ? skyState.Celestials.StarImages[imgIdx] : null;

                if (img != null)
                {
                    var texId = assets.GetOrUploadKeyedSprite(img, img.Pixels, img.Size.X, img.Size.Y);
                    var flags = GpuSpriteVertex.FlagFullbright | GpuSpriteVertex.FlagNoFogFade;
                    EmitSphereQuad(dst, in ctx, dir, camDepth, img.Size.X, img.Size.Y, texId, flags);
                }

                continue;
            }

            EmitStarCluster(dst, in ctx, clusters, in entry, dir, camDepth, equivSkyRow);
        }
    }

    private void EmitStarCluster(
        GpuSpriteVertexBuffer dst,
        in SkyPlaneContext ctx,
        StarClusterPoint[] clusters,
        in StarEntry entry,
        Vec3 dir,
        float camDepth,
        float equivSkyRow)
    {
        var start = entry.ClusterOrImageIndex;
        var end = Math.Min(start + entry.ClusterCount, LevelSkyConstants.StarClusterPoolCapacity);
        var pxScale = (SkyRadius * camDepth) / LevelRenderConstants.ProjScaleX;
        var camRight3 = new Vec3(ctx.CamRight.X, 0f, ctx.CamRight.Y);
        var anchor = ComputeSphereAnchor(in ctx, dir, camRight3, pxScale, out var horizonWorldY);
        var halfR = camRight3 * (0.5f * pxScale);
        var halfU = ctx.CamUp3 * (0.5f * pxScale);

        for (var p = start; p < end; p++)
        {
            ref readonly var pt = ref clusters[p];
            var dy = (short)pt.DeltaY;
            var ptRow = equivSkyRow + dy;

            if (ptRow >= LevelRenderConstants.DefaultHorizonY || !IsSkyRowDark(ptRow))
                continue;

            var center = anchor + camRight3 * (((short)pt.DeltaX + 0.5f) * pxScale) - ctx.CamUp3 * ((dy + 0.5f) * pxScale);

            if (center.Y <= horizonWorldY)
                continue;

            var flags = GpuSpriteVertex.FlagFullbright
                | GpuSpriteVertex.FlagNoFogFade
                | GpuSpriteVertex.FlagSolidColor
                | (((uint)pt.Color & 255u) << 16);
            dst.AddCameraQuad(center, halfR, halfU, 1f, 0f, 1f, LevelVulkanAssets.FallbackTexId, flags);
        }
    }

    private void EmitSun(GpuSpriteVertexBuffer dst, in SkyPlaneContext ctx, int skyTime)
    {
        var sun = skyState.Celestials.SunImage;

        if (sun == null)
            return;

        if (!TryProjectCelestialDir(
                in ctx, 0f, (short)LevelSkyConstants.SunSphereRadius, 0f, skyTime, skyState.Geo.MoonLatitudeOffset,
                out var dir, out var camDepth, out _))
            return;

        var texId = assets.GetOrUploadKeyedSprite(sun, sun.Pixels, sun.Size.X, sun.Size.Y);
        var flags = GpuSpriteVertex.FlagFullbright | GpuSpriteVertex.FlagNoFogFade;
        EmitSphereQuad(dst, in ctx, dir, camDepth, sun.Size.X, sun.Size.Y, texId, flags);
    }

    private void EmitMoon(
        GpuSpriteVertexBuffer dst,
        in SkyPlaneContext ctx,
        int skyTime,
        ushort sphereY,
        ushort sphereZ,
        ushort latOffset,
        in LevelSkyMoonBody body)
    {
        if (body.FramePixels.Length == 0 || body.Width == 0 || body.Height == 0)
            return;

        var dayAngle = ((session.Clock.SkyDay & LevelSkyConstants.MoonPhaseMask) << 4) * HeadingToRadians;
        var sy = (float)(short)sphereY;
        var sz = (float)(short)sphereZ;
        var rotY = sy * MathF.Cos(dayAngle) + sz * MathF.Sin(dayAngle);
        var rotZ = -sy * MathF.Sin(dayAngle) + sz * MathF.Cos(dayAngle);

        if (!TryProjectCelestialDir(in ctx, 0f, rotY, rotZ, skyTime, latOffset, out var dir, out var camDepth, out _))
            return;

        var texId = assets.GetOrUploadKeyedSprite(body.FramePixels, body.FramePixels, body.Width, body.Height);
        var flags = GpuSpriteVertex.FlagFullbright | GpuSpriteVertex.FlagNoFogFade;
        EmitSphereQuad(dst, in ctx, dir, camDepth, body.Width, body.Height, texId, flags);
    }

    private bool TryProjectCelestialDir(
        in SkyPlaneContext ctx,
        float x,
        float y,
        float z,
        int skyTime,
        ushort moonLatOffset,
        out Vec3 dir,
        out float camDepth,
        out float equivSkyRow)
    {
        dir = Vec3.Zero;
        camDepth = 0f;
        equivSkyRow = LevelRenderConstants.DefaultHorizonY;

        var timeRad = ((skyTime >> 1) & LevelSkyConstants.AngleMask) * HeadingToRadians;
        var sinT = MathF.Sin(timeRad);
        var cosT = MathF.Cos(timeRad);
        var xyX = x * cosT + y * sinT;
        var xyY = -x * sinT + y * cosT;
        var latRad = (-(skyState.Geo.PlaceLatitude + moonLatOffset) & LevelSkyConstants.AngleMask) * HeadingToRadians;
        var sinL = MathF.Sin(latRad);
        var cosL = MathF.Cos(latRad);
        var yzY = xyY * cosL + z * sinL;
        var yzZ = -xyY * sinL + z * cosL;
        var wy = -yzY;

        if (wy <= 0f)
            return false;

        var lenSq = xyX * xyX + wy * wy + yzZ * yzZ;

        if (lenSq <= 0.0001f)
            return false;

        var invLen = 1f / MathF.Sqrt(lenSq);
        dir = new(xyX * invLen, wy * invLen, yzZ * invLen);
        camDepth = dir.X * ctx.CamFwd3.X + dir.Y * ctx.CamFwd3.Y + dir.Z * ctx.CamFwd3.Z;

        if (camDepth <= MinCamDepth)
            return false;

        var horiz = MathF.Sqrt(dir.X * dir.X + dir.Z * dir.Z);
        equivSkyRow = LevelRenderConstants.DefaultHorizonY - (dir.Y / MathF.Max(horiz, 0.0001f)) * LevelRenderConstants.ProjScaleY;
        return true;
    }

    private static void EmitSphereQuad(
        GpuSpriteVertexBuffer dst,
        in SkyPlaneContext ctx,
        Vec3 dir,
        float camDepth,
        float width,
        float height,
        uint texId,
        uint flags)
    {
        var pxScale = (SkyRadius * camDepth) / LevelRenderConstants.ProjScaleX;
        var camRight3 = new Vec3(ctx.CamRight.X, 0f, ctx.CamRight.Y);
        var anchor = ComputeSphereAnchor(in ctx, dir, camRight3, pxScale, out var horizonWorldY);
        var dropY = height * pxScale * ctx.CamUp3.Y;
        var visH = height;

        if (dropY > 0.001f && anchor.Y - dropY < horizonWorldY)
        {
            var above = anchor.Y - horizonWorldY;

            if (above <= 0f)
                return;

            visH = height * Math.Clamp(above / dropY, 0f, 1f);
        }

        var rightHalf = camRight3 * (width * 0.5f * pxScale);
        var upHalf = ctx.CamUp3 * (visH * 0.5f * pxScale);
        var center = anchor + rightHalf - upHalf;
        dst.AddCameraQuad(center, rightHalf, upHalf, width, 0f, visH, texId, flags);
    }

    private static Vec3 ComputeSphereAnchor(
        in SkyPlaneContext ctx,
        Vec3 dir,
        Vec3 camRight3,
        float pxScale,
        out float horizonWorldY)
    {
        var horizonBias = 0.5f * pxScale * ctx.CamUp3.Y;
        horizonWorldY = ctx.EyeUp + horizonBias;
        return new Vec3(ctx.CamX, ctx.EyeUp, ctx.CamZ)
            + dir * SkyRadius
            + camRight3 * (-pxScale)
            + ctx.CamUp3 * (0.5f * pxScale);
    }

    private bool IsSkyRowDark(float screenY)
    {
        var dither = skyState.Palette.ActiveDitherImage;
        var row = Math.Clamp((int)screenY, 0, LevelRenderConstants.DefaultHorizonY - 1);
        var palIdx = LevelSkyConstants.SkyPaletteStartIndex;

        if (dither != null && dither.Pixels.Length >= LevelSkyConstants.DitherRowCount * LevelSkyConstants.DitherRowStride)
        {
            var gradRow = Math.Clamp(LevelSkyConstants.DitherRowCount - LevelRenderConstants.DefaultHorizonY + row, 0, 99);
            palIdx = dither.Pixels[gradRow * LevelSkyConstants.DitherRowStride];
        }

        var windowOff = skyState.Palette.SkyPaletteWindow == 0xFFFF ? 0 : skyState.Palette.SkyPaletteWindow;
        var colorOff = palIdx * 3 + windowOff;
        var buf = skyState.Palette.SkyColorsBuf;

        if ((uint)(colorOff + 2) >= (uint)buf.Length)
            return false;

        return buf[colorOff] < LevelSkyConstants.DarkSkyChannelLimit
            && buf[colorOff + 1] < LevelSkyConstants.DarkSkyChannelLimit
            && buf[colorOff + 2] < LevelSkyConstants.DarkSkyChannelLimit;
    }
}
