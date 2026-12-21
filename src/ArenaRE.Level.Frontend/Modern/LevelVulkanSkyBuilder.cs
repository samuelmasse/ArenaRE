namespace ArenaRE;

/// <summary>Builds native-resolution widescreen sky push constants, celestials, volcano, mountains, clouds, and precipitation.</summary>
[Level]
public class LevelVulkanSkyBuilder(
    WorldSession session,
    LevelSkyState skyState,
    LevelSkyPaletteController skyPalette,
    LevelClassicLightEngine lightEngine,
    LevelVulkanAssets assets,
    LevelVulkanCelestialBuilder celestialBuilder,
    LevelVulkanWeatherBuilder weatherBuilder)
{
    private const float SkyRadius = 5000f;
    private const float PixelToSkyWorld = SkyRadius / LevelRenderConstants.ProjScaleX;
    private const float HorizonFrac = (LevelRenderConstants.DefaultHorizonY + 1f) / LevelRenderConstants.ViewportHeight;
    private const float HorizonCenterY = LevelRenderConstants.ViewportHeight * 0.5f;
    private const float HalfClassicWidth = ClassicFramebuffer.Width * 0.5f;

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
        float focalY,
        Vec4 hurtTint,
        uint chasmTexId,
        uint chasmShadeRow)
    {
        skyVerts.Clear();
        weatherVerts.Clear();

        var isOutdoor = skyPalette.IsOutdoorArea;
        var isFog = isOutdoor && skyPalette.EvaluateFogActive();
        uint lightningFlashColor = 0u;
        var isLightning = isOutdoor && !isFog && weatherBuilder.TryGetLightningFlashColor(out lightningFlashColor);
        var ditherTexId = ResolveDitherTexId();
        var reversedGrad = ResolveGradientReversed();

        if (isOutdoor && !isFog)
            EmitSkyDomeObjects(in camera, focalX, isLightning);

        if (isOutdoor)
            weatherBuilder.EmitPrecipitation(weatherVerts, in camera, focalX);

        var packedMeta = (reversedGrad ? 1u : 0u)
            | ((chasmTexId & 0xFFFu) << 8)
            | ((chasmShadeRow & 0xFFu) << 20);
        var skyStartAndCount = (uint)LevelSkyConstants.SkyPaletteStartIndex
            | ((uint)LevelSkyConstants.SkyPaletteEntryCount << 8)
            | ((lightningFlashColor & 0xFFu) << 16);
        var panTexels = (camera.HeadingSteps / 128f) * ClassicFramebuffer.Width;
        var (fadeStart, fadeEnd) = ResolveChasmHorizonFade(camera.EyeUp, isOutdoor);
        var fogColor = isFog ? LevelSkyConstants.FogFillColor : lightEngine.FogFillColor;
        var sinPitch = MathF.Sin(camera.PitchRad);
        var cosPitch = MathF.Cos(camera.PitchRad);
        return new()
        {
            SkyParams = (HorizonFrac, isOutdoor ? 1f : 0f, isFog ? 1f : 0f, isLightning ? 1f : 0f),
            PaletteParams = (fogColor, ditherTexId, skyStartAndCount, packedMeta),
            HurtTint = hurtTint,
            ChasmViewParams = (focalX, panTexels, fadeStart, fadeEnd),
            PitchParams = (sinPitch, cosPitch, focalY, 0f),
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

    private void EmitSkyDomeObjects(in InterpolatedCameraPose camera, float focalX, bool isLightning)
    {
        var sinH = MathF.Sin(camera.HeadingRad);
        var cosH = MathF.Cos(camera.HeadingRad);
        var pitchExpand = 1f / MathF.Max(0.35f, MathF.Cos(camera.PitchRad));
        var halfVisPx = (HalfClassicWidth / MathF.Max(0.25f, focalX)) * pitchExpand;
        var ctx = new SkyPlaneContext(
            camera.CamX,
            camera.CamZ,
            camera.EyeUp,
            sinH,
            cosH,
            new(cosH, -sinH),
            new(sinH, cosH),
            HalfClassicWidth - halfVisPx,
            HalfClassicWidth + halfVisPx);

        if (isLightning)
        {
            weatherBuilder.EmitLightningBolt(skyVerts, in ctx);
            return;
        }

        if (session.Geography.Weather.ActiveWeatherCode == WorldGeography.WeatherClear)
            celestialBuilder.EmitCelestials(skyVerts, in ctx);

        EmitVolcano(in ctx);
        EmitHorizonTable(in ctx, isCloud: true);
        EmitHorizonTable(in ctx, isCloud: false);
    }

    private void EmitVolcano(in SkyPlaneContext ctx)
    {
        var mode = skyState.Volcano.VolcanoMode;

        if (mode == LevelSkyConstants.VolcanoModeNone)
            return;

        if (!TryProjectHorizonX(in ctx, (short)skyState.Volcano.VolcanoPosX, (short)skyState.Volcano.VolcanoPosY, out var projX))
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
        EmitScreenQuad(skyVerts, in ctx, projX - (w >> 1), pyTop, w, h, texId, flags);
    }

    private void EmitHorizonTable(in SkyPlaneContext ctx, bool isCloud)
    {
        var count = isCloud ? skyState.Horizon.CloudCount : skyState.Horizon.MountainCount;
        var table = isCloud ? skyState.Horizon.SkyClouds : skyState.Horizon.SkyMountains;
        var shadeRow = skyPalette.ActiveSkyShadeRow;
        var shadeFlag = shadeRow < 0
            ? GpuSpriteVertex.FlagFullbright
            : GpuSpriteVertex.FlagHasShadeOverride | ((uint)Math.Clamp(shadeRow, 0, 14) << 8);
        var flags = GpuSpriteVertex.FlagNoFogFade | shadeFlag;

        for (var i = 0; i < count; i++)
        {
            ref readonly var entry = ref table[i];

            if (entry.Image == null)
                continue;

            if (!TryProjectHorizonX(in ctx, (short)entry.PosX, (short)entry.PosY, out var projX))
                continue;

            var w = entry.Image.Size.X;
            var h = entry.Image.Size.Y;
            var pxLeft = projX - (w >> 1);
            var pyTop = isCloud ? (float)entry.CloudY : (LevelRenderConstants.DefaultHorizonY - h + 1f);
            var texId = assets.GetOrUploadKeyedSprite(entry.Image, entry.Image.Pixels, w, h);
            EmitScreenQuad(skyVerts, in ctx, pxLeft, pyTop, w, h, texId, flags);
        }
    }

    /// <summary>Projects a distant sky-circle world point onto classic horizontal screen pixels.</summary>
    public static bool TryProjectHorizonX(in SkyPlaneContext ctx, float posX, float posY, out float screenX)
    {
        var rotX = posX * ctx.CosH - posY * ctx.SinH;
        var rotZ = posX * ctx.SinH + posY * ctx.CosH;

        if (rotZ <= LevelSkyConstants.SkyObjectMinDepth)
        {
            screenX = 0f;
            return false;
        }

        screenX = (rotX * LevelRenderConstants.ProjScaleX) / rotZ + LevelSkyConstants.DefaultViewCenterX;
        return true;
    }

    /// <summary>Projects a classic sky-plane rectangle onto the constant-depth Modern sky billboard plane.</summary>
    public static void EmitScreenQuad(
        GpuSpriteVertexBuffer dst,
        in SkyPlaneContext ctx,
        float pxLeft,
        float pyTop,
        float width,
        float height,
        uint texId,
        uint flags)
    {
        if (pxLeft + width <= ctx.MinVisPx || pxLeft >= ctx.MaxVisPx)
            return;

        var visBot = MathF.Min(pyTop + height, LevelRenderConstants.DefaultHorizonY);

        if (visBot <= pyTop)
            return;

        var vBot = visBot - pyTop;
        var lat = (pxLeft + width * 0.5f - HalfClassicWidth) * PixelToSkyWorld;
        var cx = ctx.CamX + ctx.CamFwd.X * SkyRadius + ctx.CamRight.X * lat;
        var cz = ctx.CamZ + ctx.CamFwd.Y * SkyRadius + ctx.CamRight.Y * lat;
        var topUp = ctx.EyeUp + (HorizonCenterY - pyTop) * PixelToSkyWorld;
        var botUp = ctx.EyeUp + (HorizonCenterY - visBot) * PixelToSkyWorld;
        dst.AddBillboard(
            (cx, cz), botUp, topUp, width * 0.5f * PixelToSkyWorld, 0f, 0f,
            ctx.CamRight, ctx.CamFwd, width, 0f, vBot, false, texId, flags);
    }
}
