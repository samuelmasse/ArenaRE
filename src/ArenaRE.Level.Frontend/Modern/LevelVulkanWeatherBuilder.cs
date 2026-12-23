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
    private const float ClassicWidth = ClassicFramebuffer.Width;
    private const float ClassicHeight = LevelRenderConstants.ViewportHeight;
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
    public void EmitLightningBolt(GpuSpriteVertexBuffer skyDst, in SkyPlaneContext ctx, float focalX)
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

        var w = bolt.Size.X;
        var h = bolt.Size.Y;
        var pixels = bolt.Frames[frame];
        var texId = assets.GetOrUploadKeyedSprite(pixels, pixels, w, h);
        var pyTop = LevelRenderConstants.DefaultHorizonY - h + 1f;
        LevelVulkanSkyBuilder.EmitHorizonObject(
            skyDst, in ctx, focalX, (short)skyEffects.Lightning.BoltWorldX, (short)skyEffects.Lightning.BoltWorldY,
            pyTop, w, h, texId, GpuSpriteVertex.FlagFullbright | GpuSpriteVertex.FlagNoFogFade, allowUltrawideWiden: false);
    }

    /// <summary>Populates <paramref name="dst"/> with active outdoor rain streaks or snowflakes across the full FOV.</summary>
    public void EmitPrecipitation(GpuSpriteVertexBuffer dst, in InterpolatedCameraPose camera, float focalX, float focalY)
    {
        var weather = session.Geography.Weather.ActiveWeatherCode;

        if (weather != WorldGeography.WeatherRain && weather != WorldGeography.WeatherHeavySnow)
            return;

        var s = MathF.Sin(camera.HeadingRad);
        var c = MathF.Cos(camera.HeadingRad);
        var sp = MathF.Sin(camera.PitchRad);
        var cp = MathF.Cos(camera.PitchRad);
        var camRight = new Vec2(c, -s);
        var camFwd3 = new Vec3(cp * s, sp, cp * c);
        var camUp3 = new Vec3(-sp * s, cp, -sp * c);
        var wideScale = 1f / MathF.Max(0.15f, focalX);
        var vertScale = LevelVulkanSceneMath.BaseFocalY / MathF.Max(0.20f, focalY);
        var extraCols = wideScale > 1.05f ? (int)MathF.Ceiling((wideScale - 1f) * 0.5f) : 0;
        var extraRows = vertScale > 1.45f ? (int)MathF.Ceiling((vertScale - 1f) * 0.5f) : 0;
        var basePos = new Vec3(camera.CamX, camera.EyeUp, camera.CamZ) + camFwd3 * WeatherDepth;
        var layout = new PrecipTileLayout(
            basePos,
            camRight,
            camUp3,
            new(extraCols == 0 ? wideScale : 1f, extraRows == 0 ? vertScale : 1f),
            new((HalfClassicWidth * wideScale + 12f) * WeatherPixelScale, (HorizonCenterY * vertScale + 12f) * WeatherPixelScale),
            new(extraCols, extraRows));

        if (weather == WorldGeography.WeatherRain)
            EmitRainParticles(dst, in layout);
        else EmitSnowParticles(dst, in layout);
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

    private void EmitRainParticles(GpuSpriteVertexBuffer dst, in PrecipTileLayout layout)
    {
        var drops = skyEffects.Weather.RainDrops;
        var flags = GpuSpriteVertex.FlagFullbright
            | GpuSpriteVertex.FlagNoFogFade
            | GpuSpriteVertex.FlagSolidColor
            | ((uint)LevelSkyConstants.RainPixelColor << 16);
        var dxWorld = -2.0f * WeatherPixelScale;
        var dyWorld = -7.5f * WeatherPixelScale;
        var perpX = -dyWorld;
        var perpY = dxWorld;
        var perpInvLen = (WeatherPixelScale * 0.48f) / MathF.Max(0.0001f, MathF.Sqrt(perpX * perpX + perpY * perpY));
        var camRight = layout.CamRight;
        var camUp = layout.CamUp;
        var halfSide = new Vec3(
            camRight.X * (perpX * perpInvLen) + camUp.X * (perpY * perpInvLen),
            camUp.Y * (perpY * perpInvLen),
            camRight.Y * (perpX * perpInvLen) + camUp.Z * (perpY * perpInvLen));
        var dropDelta = new Vec3(
            camRight.X * dxWorld + camUp.X * dyWorld,
            camUp.Y * dyWorld,
            camRight.Y * dxWorld + camUp.Z * dyWorld);

        for (var tileRow = -layout.ExtraTiles.Y; tileRow <= layout.ExtraTiles.Y; tileRow++)
        {
            for (var tileCol = -layout.ExtraTiles.X; tileCol <= layout.ExtraTiles.X; tileCol++)
                EmitRainTile(dst, drops, in layout, tileCol, tileRow, dropDelta, halfSide, flags);
        }
    }

    private static void EmitRainTile(
        GpuSpriteVertexBuffer dst, RainDropState[] drops, in PrecipTileLayout layout,
        int tileCol, int tileRow, Vec3 dropDelta, Vec3 halfSide, uint flags)
    {
        var phaseY = tileCol == 0 && tileRow == 0 ? 0f : (((tileCol * 53 + tileRow * 37) & 0x7F) % ClassicHeight);
        var camRight = layout.CamRight;
        var camUp = layout.CamUp;

        for (var i = 0; i < drops.Length; i++)
        {
            ref readonly var d = ref drops[i];

            if (!d.HasDrawPosition)
                continue;

            var rawY = ((short)d.DrawY + 0.25f + phaseY) % ClassicHeight;
            var lx = (((short)d.DrawX + 0.5f - HalfClassicWidth) * layout.Scale.X + tileCol * ClassicWidth) * WeatherPixelScale;
            var ly = ((HorizonCenterY - rawY) * layout.Scale.Y - tileRow * ClassicHeight) * WeatherPixelScale;

            if (MathF.Abs(lx) > layout.MaxVis.X || MathF.Abs(ly) > layout.MaxVis.Y)
                continue;

            var topPos = new Vec3(
                layout.BasePos.X + camRight.X * lx + camUp.X * ly,
                layout.BasePos.Y + camUp.Y * ly,
                layout.BasePos.Z + camRight.Y * lx + camUp.Z * ly);
            dst.AddSlantedStreak(topPos, topPos + dropDelta, halfSide, LevelVulkanAssets.FallbackTexId, flags);
        }
    }

    private void EmitSnowParticles(GpuSpriteVertexBuffer dst, in PrecipTileLayout layout)
    {
        var flakes = skyEffects.Weather.SnowFlakes;
        var camRight = layout.CamRight;
        var camUp = layout.CamUp;
        var camRight3 = new Vec3(camRight.X, 0f, camRight.Y);
        var flags = GpuSpriteVertex.FlagFullbright
            | GpuSpriteVertex.FlagNoFogFade
            | GpuSpriteVertex.FlagSolidColor
            | ((uint)LevelSkyConstants.SnowPixelColor << 16);

        for (var tileRow = -layout.ExtraTiles.Y; tileRow <= layout.ExtraTiles.Y; tileRow++)
        {
            for (var tileCol = -layout.ExtraTiles.X; tileCol <= layout.ExtraTiles.X; tileCol++)
            {
                var phaseY = tileCol == 0 && tileRow == 0 ? 0f : (((tileCol * 47 + tileRow * 61) & 0x7F) % ClassicHeight);

                for (var i = 0; i < flakes.Length; i++)
                {
                    ref readonly var f = ref flakes[i];

                    if (!f.HasDrawPosition)
                        continue;

                    var offset = f.IsLarge ? 1.0f : 0.5f;
                    var rawY = ((short)f.DrawY + offset + phaseY) % ClassicHeight;
                    var lx = (((short)f.DrawX + offset - HalfClassicWidth) * layout.Scale.X + tileCol * ClassicWidth) * WeatherPixelScale;
                    var ly = ((HorizonCenterY - rawY) * layout.Scale.Y - tileRow * ClassicHeight) * WeatherPixelScale;

                    if (MathF.Abs(lx) > layout.MaxVis.X || MathF.Abs(ly) > layout.MaxVis.Y)
                        continue;

                    var r = WeatherPixelScale * offset;
                    var center = new Vec3(
                        layout.BasePos.X + camRight.X * lx + camUp.X * ly,
                        layout.BasePos.Y + camUp.Y * ly,
                        layout.BasePos.Z + camRight.Y * lx + camUp.Z * ly);
                    dst.AddCameraQuad(center, camRight3 * r, camUp * r, 1f, 0f, 1f, LevelVulkanAssets.FallbackTexId, flags);
                }
            }
        }
    }

    private readonly record struct PrecipTileLayout(
        Vec3 BasePos,
        Vec2 CamRight,
        Vec3 CamUp,
        Vec2 Scale,
        Vec2 MaxVis,
        Vec2i ExtraTiles);
}
