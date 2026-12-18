namespace ArenaRE;

/// <summary>Builds native-resolution widescreen sky push constants, celestials, volcano, mountains, clouds, and precipitation.</summary>
[Level]
public class LevelVulkanSkyBuilder(
    WorldSession session,
    LevelSkyState skyState,
    LevelSkyEffectState skyEffects,
    LevelSkyPaletteController skyPalette,
    LevelClassicLightEngine lightEngine,
    LevelVulkanAssets assets,
    LevelVulkanWeatherBuilder weatherBuilder)
{
    private const float SkyRadius = 5000f;
    private const float SkyCircleScale = 0.25f;
    private const float PixelToSkyWorld = SkyRadius / 160f;
    private const float HeadingToRadians = (float)(2.0 * Math.PI / 512.0);

    private readonly GpuSpriteVertexBuffer skyVerts = new();
    private readonly GpuSpriteVertexBuffer weatherVerts = new();

    /// <summary>Gets the outdoor sky celestial, volcano, mountain, and cloud vertices for the current frame.</summary>
    public ReadOnlySpan<GpuSpriteVertex> SkyVertices => skyVerts.Span;

    /// <summary>Gets the outdoor rain streak or snowflake vertices for the current frame.</summary>
    public ReadOnlySpan<GpuSpriteVertex> WeatherVertices => weatherVerts.Span;

    /// <summary>Builds sky/chasm shader push constants and populates widescreen sky-object and weather vertex buffers.</summary>
    public ArenaSkyPushConstants Build(
        in InterpolatedCameraPose camera,
        float focalX,
        Vec4 hurtTint,
        uint chasmTexId,
        uint chasmShadeRow)
    {
        skyVerts.Clear();
        weatherVerts.Clear();

        var isOutdoor = skyPalette.IsOutdoorArea;
        var isFog = isOutdoor && skyPalette.EvaluateFogActive();
        var isLightning = skyEffects.Lightning.BoltFrameIndex >= 0;
        const float horizonFrac = 0.5f;
        var reversedGrad = ResolveGradientReversed();

        if (isOutdoor && !isFog)
            EmitSkyDomeObjects(in camera);

        if (isOutdoor)
            weatherBuilder.EmitPrecipitation(weatherVerts, in camera, focalX);

        var packedMeta = (reversedGrad ? 1u : 0u)
            | ((chasmTexId & 0xFFFu) << 8)
            | ((chasmShadeRow & 0xFFu) << 20);
        var panTexels = (camera.HeadingSteps / 128f) * ClassicFramebuffer.Width;
        var (fadeStart, fadeEnd) = ResolveChasmHorizonFade(camera.EyeUp, isOutdoor);
        return new()
        {
            SkyParams = (horizonFrac, isOutdoor ? 1f : 0f, isFog ? 1f : 0f, isLightning ? 0.55f : 0f),
            PaletteParams = (
                lightEngine.FogFillColor,
                (uint)LevelSkyConstants.SkyPaletteStartIndex,
                (uint)LevelSkyConstants.SkyPaletteEntryCount,
                packedMeta),
            HurtTint = hurtTint,
            ChasmViewParams = (focalX, panTexels, fadeStart, fadeEnd),
        };
    }

    private static (float StartRows, float EndRows) ResolveChasmHorizonFade(float eyeUp, bool isOutdoor)
    {
        if (eyeUp <= 0f)
            return (0f, 0f);

        return isOutdoor ? (0.5f, 3.5f) : (3f, 8f);
    }

    private bool ResolveGradientReversed()
    {
        var dither = skyState.Palette.ActiveDitherImage;

        if (dither == null || dither.Pixels.Length < LevelSkyConstants.DitherRowCount * LevelSkyConstants.DitherRowStride)
            return false;

        var topIdx = dither.Pixels[(LevelSkyConstants.DitherRowCount - LevelRenderConstants.DefaultHorizonY) * 8];
        var botIdx = dither.Pixels[(LevelSkyConstants.DitherRowCount - 1) * 8];
        return topIdx > botIdx;
    }

    private void EmitSkyDomeObjects(in InterpolatedCameraPose camera)
    {
        var s = MathF.Sin(camera.HeadingRad);
        var c = MathF.Cos(camera.HeadingRad);
        var camRight = new Vec2(c, -s);
        var camFwd = new Vec2(s, c);

        if (session.Geography.Weather.ActiveWeatherCode == WorldGeography.WeatherClear)
            EmitCelestials(in camera, camRight, camFwd);

        EmitVolcano(in camera, camRight, camFwd);
        EmitHorizonTable(in camera, camRight, camFwd, isCloud: true);
        EmitHorizonTable(in camera, camRight, camFwd, isCloud: false);
    }

    private void EmitCelestials(in InterpolatedCameraPose camera, Vec2 camRight, Vec2 camFwd)
    {
        var skyTime = Math.Clamp(session.Clock.SkyTime, 0, 1023);
        var isNightOrTwilight = skyTime < LevelSkyConstants.DayStartSkyTime || skyTime > LevelSkyConstants.DayEndSkyTime;

        if (isNightOrTwilight && skyState.Celestials.StarFieldBuilt)
            EmitStars(in camera, camRight, camFwd, skyTime);

        if (skyTime >= LevelSkyConstants.SunriseSkyTime && skyTime < LevelSkyConstants.SunsetSkyTime)
            EmitSun(in camera, camRight, camFwd, skyTime);

        EmitMoon(
            in camera, camRight, camFwd, skyTime,
            LevelSkyConstants.Moon1SphereY, LevelSkyConstants.Moon1SphereZ, LevelSkyConstants.Moon1Latitude,
            in skyState.Moons.Moon1);
        EmitMoon(
            in camera, camRight, camFwd, skyTime,
            LevelSkyConstants.Moon2SphereY, LevelSkyConstants.Moon2SphereZ, LevelSkyConstants.Moon2Latitude,
            in skyState.Moons.Moon2);
    }

    private void EmitStars(in InterpolatedCameraPose camera, Vec2 camRight, Vec2 camFwd, int skyTime)
    {
        var starField = skyEffects.Stars.StarField;
        var clusters = skyEffects.Stars.StarClusters;

        for (var i = 0; i < LevelSkyConstants.StarFieldCount; i++)
        {
            ref readonly var entry = ref starField[i];
            var dir = ComputeCelestialWorldDir((short)entry.X, (short)entry.Y, (short)entry.Z, skyTime, skyState.Geo.MoonLatitudeOffset);

            if (dir.Y <= 0.02f)
                continue;

            var centerXZ = new Vec2(camera.CamX + dir.X * SkyRadius, camera.CamZ + dir.Z * SkyRadius);
            var centerUp = camera.EyeUp + dir.Y * SkyRadius;

            if (entry.ClusterCount == 0)
            {
                var imgIdx = entry.ClusterOrImageIndex;
                var img = (uint)imgIdx < (uint)skyState.Celestials.StarImages.Length ? skyState.Celestials.StarImages[imgIdx] : null;

                if (img != null)
                    EmitSkySprite(centerXZ, centerUp, img, img.Pixels, img.Size.X, img.Size.Y, camRight, camFwd, shadeRow: -1);

                continue;
            }

            var start = entry.ClusterOrImageIndex;
            var end = Math.Min(start + entry.ClusterCount, LevelSkyConstants.StarClusterPoolCapacity);

            for (var p = start; p < end; p++)
            {
                ref readonly var pt = ref clusters[p];
                var sx = centerXZ.X + camRight.X * ((short)pt.DeltaX * PixelToSkyWorld);
                var sz = centerXZ.Y + camRight.Y * ((short)pt.DeltaX * PixelToSkyWorld);
                var sy = centerUp - ((short)pt.DeltaY * PixelToSkyWorld);
                var size = PixelToSkyWorld * 0.7f;
                var flags = GpuSpriteVertex.FlagFullbright
                    | GpuSpriteVertex.FlagNoFogFade
                    | GpuSpriteVertex.FlagSolidColor
                    | (((uint)pt.Color & 255u) << 16);
                skyVerts.AddBillboard(
                    (sx, sz), sy - size, sy + size, size, 0f, 0f, camRight, camFwd, 1f, 1f, false, LevelVulkanAssets.FallbackTexId, flags);
            }
        }
    }

    private void EmitSun(in InterpolatedCameraPose camera, Vec2 camRight, Vec2 camFwd, int skyTime)
    {
        var sun = skyState.Celestials.SunImage;

        if (sun == null)
            return;

        var dir = ComputeCelestialWorldDir(0, (short)LevelSkyConstants.SunSphereRadius, 0, skyTime, skyState.Geo.MoonLatitudeOffset);

        if (dir.Y <= -0.15f)
            return;

        var centerXZ = new Vec2(camera.CamX + dir.X * SkyRadius, camera.CamZ + dir.Z * SkyRadius);
        var centerUp = camera.EyeUp + dir.Y * SkyRadius;
        EmitSkySprite(centerXZ, centerUp, sun, sun.Pixels, sun.Size.X, sun.Size.Y, camRight, camFwd, shadeRow: -1);
    }

    private void EmitMoon(
        in InterpolatedCameraPose camera,
        Vec2 camRight,
        Vec2 camFwd,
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
        var dir = ComputeCelestialWorldDir(0f, rotY, rotZ, skyTime, latOffset);

        if (dir.Y <= -0.15f)
            return;

        var centerXZ = new Vec2(camera.CamX + dir.X * SkyRadius, camera.CamZ + dir.Z * SkyRadius);
        var centerUp = camera.EyeUp + dir.Y * SkyRadius;
        EmitSkySprite(centerXZ, centerUp, body.FramePixels, body.FramePixels, body.Width, body.Height, camRight, camFwd, shadeRow: -1);
    }

    private void EmitVolcano(in InterpolatedCameraPose camera, Vec2 camRight, Vec2 camFwd)
    {
        var mode = skyState.Volcano.VolcanoMode;

        if (mode == LevelSkyConstants.VolcanoModeNone)
            return;

        object? key = null;
        ReadOnlySpan<byte> pixels = [];
        var w = 0;
        var h = 0;

        if (mode == LevelSkyConstants.VolcanoModeFarImg && skyState.Volcano.VolcanoFarImg != null)
        {
            key = skyState.Volcano.VolcanoFarImg;
            pixels = skyState.Volcano.VolcanoFarImg.Pixels;
            w = skyState.Volcano.VolcanoFarImg.Size.X;
            h = skyState.Volcano.VolcanoFarImg.Size.Y;
        }
        else if (skyState.Volcano.VolcanoNearDfa != null && skyState.Volcano.VolcanoNearDfa.Frames.Count > 0)
        {
            var dfa = skyState.Volcano.VolcanoNearDfa;
            var frame = dfa.Frames[(int)(skyState.Volcano.VolcanoFrameCounter % (uint)dfa.Frames.Count)];
            key = frame;
            pixels = frame;
            w = dfa.Size.X;
            h = dfa.Size.Y;
        }

        if (key == null || w <= 0 || h <= 0)
            return;

        var cx = camera.CamX + (short)skyState.Volcano.VolcanoPosX * SkyCircleScale;
        var cz = camera.CamZ + (short)skyState.Volcano.VolcanoPosY * SkyCircleScale;
        var botUp = camera.EyeUp - PixelToSkyWorld;
        var topUp = botUp + h * PixelToSkyWorld;
        var texId = assets.GetOrUploadKeyedSprite(key, pixels, w, h);
        var flags = GpuSpriteVertex.FlagFullbright | GpuSpriteVertex.FlagNoFogFade;
        skyVerts.AddBillboard((cx, cz), botUp, topUp, w * PixelToSkyWorld * 0.5f, 0f, 0f, camRight, camFwd, w, h, false, texId, flags);
    }

    private void EmitHorizonTable(in InterpolatedCameraPose camera, Vec2 camRight, Vec2 camFwd, bool isCloud)
    {
        var count = isCloud ? skyState.Horizon.CloudCount : skyState.Horizon.MountainCount;
        var table = isCloud ? skyState.Horizon.SkyClouds : skyState.Horizon.SkyMountains;
        var shadeRow = skyPalette.ActiveSkyShadeRow;

        for (var i = 0; i < count; i++)
        {
            ref readonly var entry = ref table[i];

            if (entry.Image == null)
                continue;

            var w = entry.Image.Size.X;
            var h = entry.Image.Size.Y;
            var cx = camera.CamX + (short)entry.PosX * SkyCircleScale;
            var cz = camera.CamZ + (short)entry.PosY * SkyCircleScale;
            var botUp = isCloud
                ? camera.EyeUp + (LevelRenderConstants.DefaultHorizonY - (entry.CloudY + h)) * PixelToSkyWorld
                : camera.EyeUp - PixelToSkyWorld;
            var topUp = botUp + h * PixelToSkyWorld;
            var texId = assets.GetOrUploadKeyedSprite(entry.Image, entry.Image.Pixels, w, h);
            var shadeFlag = shadeRow < 0
                ? GpuSpriteVertex.FlagFullbright
                : GpuSpriteVertex.FlagHasShadeOverride | ((uint)Math.Clamp(shadeRow, 0, 14) << 8);
            var flags = GpuSpriteVertex.FlagNoFogFade | shadeFlag;
            skyVerts.AddBillboard((cx, cz), botUp, topUp, w * PixelToSkyWorld * 0.5f, 0f, 0f, camRight, camFwd, w, h, false, texId, flags);
        }
    }

    private void EmitSkySprite(
        Vec2 centerXZ,
        float centerUp,
        object cacheKey,
        ReadOnlySpan<byte> pixels,
        int w,
        int h,
        Vec2 camRight,
        Vec2 camFwd,
        int shadeRow)
    {
        var texId = assets.GetOrUploadKeyedSprite(cacheKey, pixels, w, h);
        var halfW = w * PixelToSkyWorld * 0.5f;
        var halfH = h * PixelToSkyWorld * 0.5f;
        var shadeFlag = shadeRow < 0
            ? GpuSpriteVertex.FlagFullbright
            : GpuSpriteVertex.FlagHasShadeOverride | ((uint)Math.Clamp(shadeRow, 0, 14) << 8);
        var flags = GpuSpriteVertex.FlagNoFogFade | shadeFlag;
        skyVerts.AddBillboard(centerXZ, centerUp - halfH, centerUp + halfH, halfW, 0f, 0f, camRight, camFwd, w, h, false, texId, flags);
    }

    private Vec3 ComputeCelestialWorldDir(float x, float y, float z, int skyTime, ushort moonLatOffset)
    {
        var timeRad = ((skyTime >> 1) & LevelSkyConstants.AngleMask) * HeadingToRadians;
        var xyX = x * MathF.Cos(timeRad) + y * MathF.Sin(timeRad);
        var xyY = -x * MathF.Sin(timeRad) + y * MathF.Cos(timeRad);
        var latRad = (-(skyState.Geo.PlaceLatitude + moonLatOffset) & LevelSkyConstants.AngleMask) * HeadingToRadians;
        var yzY = xyY * MathF.Cos(latRad) + z * MathF.Sin(latRad);
        var yzZ = -xyY * MathF.Sin(latRad) + z * MathF.Cos(latRad);
        var len = MathF.Sqrt(xyX * xyX + yzY * yzY + yzZ * yzZ);

        if (len < 0.001f)
            return new(0f, 1f, 0f);

        return new(xyX / len, -yzY / len, yzZ / len);
    }
}
