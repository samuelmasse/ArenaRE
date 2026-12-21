namespace ArenaRE;

/// <summary>Emits outdoor slanted rain streaks, drifting snowflakes, and thunderstorm lightning into widescreen 3D vertices.</summary>
[Level]
public class LevelVulkanWeatherBuilder(
    AppArenaContent content,
    WorldSession session,
    LevelSkyState skyState,
    LevelSkyEffectState skyEffects,
    LevelVulkanAssets assets)
{
    private const float WeatherDepth = 64f;
    private const float WeatherPixelScale = WeatherDepth / LevelRenderConstants.ProjScaleX;
    private const float HalfClassicWidth = ClassicFramebuffer.Width * 0.5f;
    private const float HorizonCenterY = LevelRenderConstants.ViewportHeight * 0.5f;

    /// <summary>Resolves the active thunderstorm sky flash palette index when a lightning strike is in progress.</summary>
    public bool TryGetLightningFlashColor(out uint flashPaletteIndex)
    {
        flashPaletteIndex = 0u;
        var frame = ResolveActiveLightningFrame();

        if ((uint)frame >= LevelSkyConstants.LightningFrameCount || !content.IsLoaded)
            return false;

        var flashColors = content.Catalog.Tables.Domains.Media.Renderer.SkyMotion.LightningFlashColors;
        flashPaletteIndex = (uint)frame < (uint)flashColors.Length ? flashColors[frame] : 0xFFu;
        return true;
    }

    /// <summary>Emits the active animated thunderstorm horizon lightning bolt quad into <paramref name="skyDst"/>.</summary>
    public void EmitLightningBolt(GpuSpriteVertexBuffer skyDst, in SkyPlaneContext ctx)
    {
        var frame = ResolveActiveLightningFrame();

        if ((uint)frame >= LevelSkyConstants.LightningFrameCount || !content.IsLoaded)
            return;

        var variant = skyEffects.Lightning.BoltVariant;

        if ((uint)variant >= LevelSkyConstants.LightningVariantCount)
            return;

        var bolt = EnsureBoltSpriteLoaded(variant);

        if (bolt == null || frame >= bolt.Frames.Count)
            return;

        if (!LevelVulkanSkyBuilder.TryProjectHorizonX(
                in ctx, (short)skyEffects.Lightning.BoltWorldX, (short)skyEffects.Lightning.BoltWorldY, out var projX))
            return;

        var w = bolt.Size.X;
        var h = bolt.Size.Y;
        var pixels = bolt.Frames[frame];
        var texId = assets.GetOrUploadKeyedSprite(pixels, pixels, w, h);
        var pyTop = LevelRenderConstants.DefaultHorizonY - h + 1f;
        LevelVulkanSkyBuilder.EmitScreenQuad(
            skyDst, in ctx, projX - (w >> 1), pyTop, w, h, texId,
            GpuSpriteVertex.FlagFullbright | GpuSpriteVertex.FlagNoFogFade);
    }

    /// <summary>Populates <paramref name="dst"/> with active outdoor rain streaks or snowflakes across the widescreen FOV.</summary>
    public void EmitPrecipitation(GpuSpriteVertexBuffer dst, in InterpolatedCameraPose camera, float focalX)
    {
        var weather = session.Geography.Weather.ActiveWeatherCode;

        if (weather != WorldGeography.WeatherRain && weather != WorldGeography.WeatherHeavySnow)
            return;

        var s = MathF.Sin(camera.HeadingRad);
        var c = MathF.Cos(camera.HeadingRad);
        var sp = MathF.Sin(camera.PitchRad);
        var cp = MathF.Cos(camera.PitchRad);
        var camRight = new Vec2(c, -s);
        var camFwd = new Vec2(s, c);
        var camFwd3 = new Vec3(cp * s, sp, cp * c);
        var camUp3 = new Vec3(-sp * s, cp, -sp * c);
        var wideScale = 1f / MathF.Max(0.35f, focalX);
        var basePos = new Vec3(camera.CamX, camera.EyeUp, camera.CamZ) + camFwd3 * WeatherDepth;

        if (weather == WorldGeography.WeatherRain)
            EmitRainParticles(dst, basePos, camRight, camUp3, wideScale);
        else EmitSnowParticles(dst, basePos, camRight, camUp3, camFwd, wideScale);
    }

    private int ResolveActiveLightningFrame() =>
        skyEffects.Lightning.RenderedBoltFrameIndex != -2
            ? skyEffects.Lightning.RenderedBoltFrameIndex
            : skyEffects.Lightning.BoltFrameIndex;

    private CfaGraphic? EnsureBoltSpriteLoaded(int variant)
    {
        var existing = skyState.Celestials.BoltSprites[variant];

        if (existing != null)
            return existing;

        var template = content.Catalog.Tables.Domains.Media.Renderer.SkyAssets.Celestials.Bolt;

        if (string.IsNullOrEmpty(template))
            return null;

        var boltName = LevelSkyMath.SubstituteSingleDigit(template, 6, (char)('1' + variant));

        if (!content.Archive.TryReadAllBytes(boltName, out var raw))
            return null;

        return skyState.Celestials.BoltSprites[variant] = CfaGraphic.Parse(raw, compressed: false);
    }

    private void EmitRainParticles(
        GpuSpriteVertexBuffer dst,
        Vec3 basePos,
        Vec2 camRight,
        Vec3 camUp,
        float wideScale)
    {
        var drops = skyEffects.Weather.RainDrops;
        var flags = GpuSpriteVertex.FlagFullbright
            | GpuSpriteVertex.FlagNoFogFade
            | GpuSpriteVertex.FlagSolidColor
            | ((uint)LevelSkyConstants.RainPixelColor << 16);
        // Classic rain streaks span 8 pixels from (0, 0) to (-2, +7).
        var dxWorld = -2.0f * WeatherPixelScale;
        var dyWorld = -7.5f * WeatherPixelScale;
        var perpX = -dyWorld;
        var perpY = dxWorld;
        var perpInvLen = (WeatherPixelScale * 0.48f) / MathF.Max(0.0001f, MathF.Sqrt(perpX * perpX + perpY * perpY));
        var halfSide = new Vec3(
            camRight.X * (perpX * perpInvLen) + camUp.X * (perpY * perpInvLen),
            camUp.Y * (perpY * perpInvLen),
            camRight.Y * (perpX * perpInvLen) + camUp.Z * (perpY * perpInvLen));

        for (var i = 0; i < drops.Length; i++)
        {
            ref readonly var d = ref drops[i];

            if (!d.HasDrawPosition)
                continue;

            var lx = ((short)d.DrawX + 0.5f - HalfClassicWidth) * wideScale * WeatherPixelScale;
            var ly = (HorizonCenterY - ((short)d.DrawY + 0.25f)) * WeatherPixelScale;
            var topPos = new Vec3(
                basePos.X + camRight.X * lx + camUp.X * ly,
                basePos.Y + camUp.Y * ly,
                basePos.Z + camRight.Y * lx + camUp.Z * ly);
            var botPos = new Vec3(
                topPos.X + camRight.X * dxWorld + camUp.X * dyWorld,
                topPos.Y + camUp.Y * dyWorld,
                topPos.Z + camRight.Y * dxWorld + camUp.Z * dyWorld);
            dst.AddSlantedStreak(topPos, botPos, halfSide, LevelVulkanAssets.FallbackTexId, flags);
        }
    }

    private void EmitSnowParticles(
        GpuSpriteVertexBuffer dst,
        Vec3 basePos,
        Vec2 camRight,
        Vec3 camUp,
        Vec2 camFwd,
        float wideScale)
    {
        var flakes = skyEffects.Weather.SnowFlakes;
        var flags = GpuSpriteVertex.FlagFullbright
            | GpuSpriteVertex.FlagNoFogFade
            | GpuSpriteVertex.FlagSolidColor
            | ((uint)LevelSkyConstants.SnowPixelColor << 16);

        for (var i = 0; i < flakes.Length; i++)
        {
            ref readonly var f = ref flakes[i];

            if (!f.HasDrawPosition)
                continue;

            var offset = f.IsLarge ? 1.0f : 0.5f;
            var lx = ((short)f.DrawX + offset - HalfClassicWidth) * wideScale * WeatherPixelScale;
            var ly = (HorizonCenterY - ((short)f.DrawY + offset)) * WeatherPixelScale;
            var r = WeatherPixelScale * offset;
            var px = basePos.X + camRight.X * lx + camUp.X * ly;
            var py = basePos.Y + camUp.Y * ly;
            var pz = basePos.Z + camRight.Y * lx + camUp.Z * ly;
            dst.AddBillboard(
                (px, pz),
                py - r,
                py + r,
                r,
                0f,
                0f,
                camRight,
                camFwd,
                1f,
                1f,
                false,
                LevelVulkanAssets.FallbackTexId,
                flags);
        }
    }
}
