namespace ArenaRE;

/// <summary>Shared camera-space projection parameters for constant-depth Modern Vulkan sky quads.</summary>
public readonly record struct SkyPlaneContext(
    float CamX,
    float CamZ,
    float EyeUp,
    float SinH,
    float CosH,
    Vec2 CamRight,
    Vec2 CamFwd,
    float MinVisPx,
    float MaxVisPx);

/// <summary>Projects and emits outdoor sun, Masser/Secunda moons, and dark-sky star clusters onto the Modern sky plane.</summary>
[Level]
public class LevelVulkanCelestialBuilder(
    WorldSession session,
    LevelSkyState skyState,
    LevelSkyEffectState skyEffects,
    LevelVulkanAssets assets)
{
    private const float HeadingToRadians = (float)(2.0 * Math.PI / 512.0);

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

            if (!TryProjectCelestial(
                    in ctx, (short)entry.X, (short)entry.Y, (short)entry.Z, skyTime, skyState.Geo.MoonLatitudeOffset,
                    out var px, out var py))
                continue;

            if (entry.ClusterCount == 0)
            {
                if (py <= 0f || py >= LevelRenderConstants.DefaultHorizonY || !IsSkyRowDark(py))
                    continue;

                var imgIdx = entry.ClusterOrImageIndex;
                var img = (uint)imgIdx < (uint)skyState.Celestials.StarImages.Length ? skyState.Celestials.StarImages[imgIdx] : null;

                if (img != null)
                {
                    var texId = assets.GetOrUploadKeyedSprite(img, img.Pixels, img.Size.X, img.Size.Y);
                    var flags = GpuSpriteVertex.FlagFullbright | GpuSpriteVertex.FlagNoFogFade;
                    LevelVulkanSkyBuilder.EmitScreenQuad(dst, in ctx, px, py, img.Size.X, img.Size.Y, texId, flags);
                }

                continue;
            }

            EmitStarCluster(dst, in ctx, clusters, in entry, px, py);
        }
    }

    private void EmitStarCluster(
        GpuSpriteVertexBuffer dst,
        in SkyPlaneContext ctx,
        StarClusterPoint[] clusters,
        in StarEntry entry,
        float baseX,
        float baseY)
    {
        var start = entry.ClusterOrImageIndex;
        var end = Math.Min(start + entry.ClusterCount, LevelSkyConstants.StarClusterPoolCapacity);

        for (var p = start; p < end; p++)
        {
            ref readonly var pt = ref clusters[p];
            var sx = baseX + (short)pt.DeltaX;
            var sy = baseY + (short)pt.DeltaY;

            if (sy <= 0f || sy >= LevelRenderConstants.DefaultHorizonY || !IsSkyRowDark(sy))
                continue;

            var flags = GpuSpriteVertex.FlagFullbright
                | GpuSpriteVertex.FlagNoFogFade
                | GpuSpriteVertex.FlagSolidColor
                | (((uint)pt.Color & 255u) << 16);
            LevelVulkanSkyBuilder.EmitScreenQuad(dst, in ctx, sx, sy, 1f, 1f, LevelVulkanAssets.FallbackTexId, flags);
        }
    }

    private void EmitSun(GpuSpriteVertexBuffer dst, in SkyPlaneContext ctx, int skyTime)
    {
        var sun = skyState.Celestials.SunImage;

        if (sun == null)
            return;

        if (!TryProjectCelestial(
                in ctx, 0f, (short)LevelSkyConstants.SunSphereRadius, 0f, skyTime, skyState.Geo.MoonLatitudeOffset,
                out var px, out var py))
            return;

        var texId = assets.GetOrUploadKeyedSprite(sun, sun.Pixels, sun.Size.X, sun.Size.Y);
        var flags = GpuSpriteVertex.FlagFullbright | GpuSpriteVertex.FlagNoFogFade;
        LevelVulkanSkyBuilder.EmitScreenQuad(dst, in ctx, px, py, sun.Size.X, sun.Size.Y, texId, flags);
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

        if (!TryProjectCelestial(in ctx, 0f, rotY, rotZ, skyTime, latOffset, out var px, out var py))
            return;

        var texId = assets.GetOrUploadKeyedSprite(body.FramePixels, body.FramePixels, body.Width, body.Height);
        var flags = GpuSpriteVertex.FlagFullbright | GpuSpriteVertex.FlagNoFogFade;
        LevelVulkanSkyBuilder.EmitScreenQuad(dst, in ctx, px, py, body.Width, body.Height, texId, flags);
    }

    private bool TryProjectCelestial(
        in SkyPlaneContext ctx,
        float x,
        float y,
        float z,
        int skyTime,
        ushort moonLatOffset,
        out float screenX,
        out float screenY)
    {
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
        var rotX = xyX * ctx.CosH - yzZ * ctx.SinH;
        var rotZ = xyX * ctx.SinH + yzZ * ctx.CosH;

        if (rotZ <= LevelSkyConstants.CelestialMinDepth)
        {
            screenX = 0f;
            screenY = 0f;
            return false;
        }

        screenX = (rotX * LevelRenderConstants.ProjScaleX) / rotZ + LevelSkyConstants.DefaultViewCenterX;
        screenY = (yzY * LevelRenderConstants.ProjScaleY) / rotZ + LevelRenderConstants.DefaultHorizonY;
        return true;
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
