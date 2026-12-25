namespace ArenaRE;

/// <summary>Builds native-resolution widescreen sky push constants, celestials, volcano, mountains, clouds, and precipitation.</summary>
[Level]
public class LevelVulkanSkyBuilder(
    WorldSession session,
    LevelSkyState skyState,
    LevelSkyPaletteController skyPalette,
    LevelVulkanAssets assets,
    LevelVulkanCelestialBuilder celestialBuilder,
    LevelVulkanWeatherBuilder weatherBuilder)
{
    private const float SkyRadius = 5000f;
    private const float HorizonFrac = (LevelRenderConstants.DefaultHorizonY + 1f) / LevelRenderConstants.ViewportHeight;
    private const float HorizonCenterY = LevelRenderConstants.ViewportHeight * 0.5f;
    private const float HalfClassicWidth = ClassicFramebuffer.Width * 0.5f;

    private readonly GpuSpriteVertexBuffer skyVerts = new();
    private readonly GpuSpriteVertexBuffer weatherVerts = new();

    /// <summary>Gets the outdoor sky celestial, volcano, mountain, and cloud vertices for the current frame.</summary>
    public ReadOnlySpan<GpuSpriteVertex> SkyVertices => skyVerts.Span;

    /// <summary>Gets the outdoor rain streak or snowflake vertices for the current frame.</summary>
    public ReadOnlySpan<GpuSpriteVertex> WeatherVertices => weatherVerts.Span;

    /// <summary>Captures current sky fog and horizon shade row right after Classic world draw.</summary>
    public (bool IsSkyFog, int ActiveSkyShadeRow) CaptureSkyFogState() =>
        (skyPalette.EvaluateFogActive(), skyPalette.ActiveSkyShadeRow);

    /// <summary>Builds sky/chasm shader push constants and populates widescreen sky-object and weather vertex buffers.</summary>
    public ArenaSkyPushConstants Build(
        in InterpolatedCameraPose camera, float focalX, float focalY, Vec4 hurtTint,
        uint chasmTexId, uint chasmShadeRow, float chasmSurfaceUp,
        in ModernLightSnapshot light, bool isModernUiActive, bool useClassicFogGrid)
    {
        skyVerts.Clear();
        weatherVerts.Clear();

        var isOutdoor = skyPalette.IsOutdoorArea;
        var isSkyFog = isOutdoor && light.Fog.IsSkyFog;
        var staleFogSky = isOutdoor && !isSkyFog && !isModernUiActive ? light.Fog.StaleFogSkyMode : (byte)0;
        var suppressSkyGrad = staleFogSky != 0;
        uint lightningFlashColor = 0u;
        var isLightning = isOutdoor && !isSkyFog && weatherBuilder.TryGetLightningFlashColor(out lightningFlashColor);

        if (isOutdoor && !isSkyFog)
            EmitSkyDomeObjects(in camera, focalX, isLightning, light.SkyWater.ActiveSkyShadeRow, suppressSkyGrad);

        if (isOutdoor)
            weatherBuilder.EmitPrecipitation(weatherVerts, in camera, focalX, focalY);

        return PackSkyPushConstants(
            in camera, focalX, focalY, hurtTint, chasmTexId, chasmShadeRow, chasmSurfaceUp,
            in light, isOutdoor, isSkyFog, staleFogSky, isLightning, lightningFlashColor,
            isModernUiActive, useClassicFogGrid);
    }

    private ArenaSkyPushConstants PackSkyPushConstants(
        in InterpolatedCameraPose camera, float focalX, float focalY, Vec4 hurtTint,
        uint chasmTexId, uint chasmShadeRow, float chasmSurfaceUp, in ModernLightSnapshot light,
        bool isOutdoor, bool isSkyFog, byte staleFogSky, bool isLightning, uint lightningFlashColor,
        bool isModernUiActive, bool useClassicFogGrid)
    {
        var skipSkyGrad = isSkyFog || staleFogSky != 0 || (!isOutdoor && light.Fog.IsFogActive);
        var isFogOverlay = isOutdoor
            && light.Fog.IsFogOverlayActive
            && (isModernUiActive || light.Fog.IsFogOverlayApplied);
        var packedMeta = (ResolveGradientReversed() ? 1u : 0u)
            | (isFogOverlay ? 2u : 0u)
            | (!isModernUiActive && !isOutdoor && light.Fog.FloorUsedNormalLight ? 4u : 0u)
            | (useClassicFogGrid ? 8u : 0u)
            | ((chasmTexId & 0xFFFu) << 8)
            | ((chasmShadeRow & 0xFFu) << 20);
        var skyStartAndCount = (uint)LevelSkyConstants.SkyPaletteStartIndex
            | ((uint)LevelSkyConstants.SkyPaletteEntryCount << 8)
            | ((lightningFlashColor & 0xFFu) << 16);
        var (fadeStart, fadeEnd) = ResolveChasmHorizonFade(camera.EyeUp, isOutdoor);
        var fogColor = staleFogSky switch
        {
            1 => 0u,
            2 => (uint)LevelLightConstants.FogFillColorValue,
            _ => (uint)light.Fog.FogFillColor,
        };
        return new()
        {
            SkyParams = (HorizonFrac, isOutdoor ? 1f : 0f, skipSkyGrad ? 1f : 0f, isLightning ? 1f : 0f),
            PaletteParams = (fogColor, ResolveDitherTexId(), skyStartAndCount, packedMeta),
            HurtTint = hurtTint,
            ChasmViewParams = (focalX, MathF.Cos(camera.HeadingRad), fadeStart, fadeEnd),
            PitchParams = (MathF.Sin(camera.PitchRad), MathF.Cos(camera.PitchRad), focalY, LevelVulkanSceneMath.BaseFocalY),
            ChasmPlaneParams = (camera.CamX, camera.CamZ, MathF.Max(camera.EyeUp - chasmSurfaceUp, 12f), MathF.Sin(camera.HeadingRad)),
        };
    }

    private uint ResolveDitherTexId()
    {
        var dither = skyState.Palette.ActiveDitherImage;

        if (dither == null || dither.Size.X <= 0 || dither.Size.Y <= 0)
            return 0u;

        var id = assets.GetOrUploadKeyedSprite(dither, dither.Pixels, dither.Size.X, dither.Size.Y);
        return id == LevelVulkanAssets.FallbackTexId ? 0u : id;
    }

    private static (float StartRows, float EndRows) ResolveChasmHorizonFade(float eyeUp, bool isOutdoor)
    {
        if (eyeUp <= 0f)
            return (0f, 0f);

        return isOutdoor ? (0.5f, 3.5f) : (7.5f, 10.5f);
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

    private void EmitSkyDomeObjects(
        in InterpolatedCameraPose camera, float focalX, bool isLightning, int skyShadeRow, bool skipCelestials)
    {
        var sinH = MathF.Sin(camera.HeadingRad);
        var cosH = MathF.Cos(camera.HeadingRad);
        var sinP = MathF.Sin(camera.PitchRad);
        var cosP = MathF.Cos(camera.PitchRad);
        var pitchExpand = 1f / MathF.Max(0.15f, cosP);
        var halfVisPx = (HalfClassicWidth / MathF.Max(0.15f, focalX)) * pitchExpand;
        var ctx = new SkyPlaneContext(
            new(camera.CamX, camera.EyeUp, camera.CamZ),
            new(cosH, -sinH),
            new(sinH, cosH),
            new(-sinP * sinH, cosP, -sinP * cosH),
            new(cosP * sinH, sinP, cosP * cosH),
            new(HalfClassicWidth - halfVisPx, HalfClassicWidth + halfVisPx));

        if (isLightning)
        {
            weatherBuilder.EmitLightningBolt(skyVerts, in ctx, focalX);
            return;
        }

        if (!skipCelestials && session.Geography.Weather.ActiveWeatherCode == WorldGeography.WeatherClear)
            celestialBuilder.EmitCelestials(skyVerts, in ctx);

        EmitVolcano(in ctx, focalX);
        EmitHorizonTable(in ctx, focalX, isCloud: true, skyShadeRow);
        EmitHorizonTable(in ctx, focalX, isCloud: false, skyShadeRow);
    }

    private void EmitVolcano(in SkyPlaneContext ctx, float focalX)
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

        var pyTop = mode == LevelSkyConstants.VolcanoModeFarImg
            ? LevelRenderConstants.DefaultHorizonY - h + 2f
            : LevelRenderConstants.DefaultHorizonY - h + 1f;
        var texId = assets.GetOrUploadKeyedSprite(key, pixels, w, h);
        var flags = GpuSpriteVertex.FlagFullbright | GpuSpriteVertex.FlagNoFogFade;
        EmitHorizonObject(
            skyVerts, in ctx, focalX, (short)skyState.Volcano.VolcanoPosX, (short)skyState.Volcano.VolcanoPosY,
            pyTop, w, h, texId, flags, allowUltrawideWiden: false);
    }

    private void EmitHorizonTable(in SkyPlaneContext ctx, float focalX, bool isCloud, int shadeRow)
    {
        var count = isCloud ? skyState.Horizon.CloudCount : skyState.Horizon.MountainCount;
        var table = isCloud ? skyState.Horizon.SkyClouds : skyState.Horizon.SkyMountains;
        var shadeFlag = shadeRow < 0
            ? GpuSpriteVertex.FlagFullbright
            : GpuSpriteVertex.FlagHasShadeOverride | ((uint)Math.Clamp(shadeRow, 0, 14) << 8);
        var flags = GpuSpriteVertex.FlagNoFogFade | shadeFlag;

        for (var i = 0; i < count; i++)
        {
            ref readonly var entry = ref table[i];

            if (entry.Image == null)
                continue;

            var w = entry.Image.Size.X;
            var h = entry.Image.Size.Y;
            var pyTop = isCloud ? (float)entry.CloudY : (LevelRenderConstants.DefaultHorizonY - h + 1f);
            var texId = assets.GetOrUploadKeyedSprite(entry.Image, entry.Image.Pixels, w, h);
            EmitHorizonObject(
                skyVerts, in ctx, focalX, (short)entry.PosX, (short)entry.PosY,
                pyTop, w, h, texId, flags, allowUltrawideWiden: true);
        }
    }

    /// <summary>Projects a sky-circle horizon object radially onto the sky cylinder without ultrawide edge pop-out.</summary>
    public static void EmitHorizonObject(
        GpuSpriteVertexBuffer dst, in SkyPlaneContext ctx, float focalX, float posX, float posY,
        float pyTop, float width, float height, uint texId, uint flags, bool allowUltrawideWiden)
    {
        var lenSq = posX * posX + posY * posY;

        if (lenSq <= 0.0001f)
            return;

        var invLen = 1f / MathF.Sqrt(lenSq);
        var dirX = posX * invLen;
        var dirZ = posY * invLen;
        var horizDepth = dirX * ctx.CamFwd.X + dirZ * ctx.CamFwd.Y;

        if (horizDepth <= 0.05f)
            return;

        var horizRight = dirX * ctx.CamRight.X + dirZ * ctx.CamRight.Y;
        var projX = (horizRight / horizDepth) * LevelRenderConstants.ProjScaleX + LevelSkyConstants.DefaultViewCenterX;
        var effWidth = width * ComputeUltrawideWiden(focalX, horizDepth, allowUltrawideWiden);
        var pxLeft = projX - effWidth * 0.5f;

        if (pxLeft + effWidth <= ctx.VisPxRange.X || pxLeft >= ctx.VisPxRange.Y)
            return;

        var visBot = MathF.Min(pyTop + height, LevelRenderConstants.DefaultHorizonY);

        if (visBot <= pyTop)
            return;

        var pxScale = (SkyRadius * horizDepth) / LevelRenderConstants.ProjScaleX;
        var cx = ctx.CamPos.X + dirX * SkyRadius;
        var cz = ctx.CamPos.Z + dirZ * SkyRadius;
        var topUp = ctx.CamPos.Y + (HorizonCenterY - pyTop) * pxScale;
        var botUp = ctx.CamPos.Y + (HorizonCenterY - visBot) * pxScale;
        dst.AddBillboard(
            (cx, cz), botUp, topUp, effWidth * 0.5f * pxScale, 0f, 0f,
            ctx.CamRight, ctx.CamFwd, width, 0f, visBot - pyTop, false, texId, flags);
    }

    private static float ComputeUltrawideWiden(float focalX, float horizDepth, bool allowUltrawideWiden)
    {
        if (!allowUltrawideWiden || focalX >= 0.99f)
            return 1f;

        var wideBlend = Math.Clamp((1f - focalX) * 2.5f, 0f, 1f);
        var targetWiden = Math.Clamp(1f / MathF.Max(0.45f, horizDepth), 1f, 2.2f);
        return 1f + (targetWiden - 1f) * wideBlend;
    }
}
