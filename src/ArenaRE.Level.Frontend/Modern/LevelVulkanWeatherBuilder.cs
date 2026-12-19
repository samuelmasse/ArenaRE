namespace ArenaRE;

/// <summary>Emits outdoor rain streaks and drifting snowflakes into widescreen 3D billboard vertices.</summary>
[Level]
public class LevelVulkanWeatherBuilder(WorldSession session, LevelSkyEffectState skyEffects)
{
    private const float WeatherDepth = 64f;
    private const float WeatherPixelScale = WeatherDepth / 160f;

    /// <summary>Populates <paramref name="dst"/> with active outdoor rain streaks or snowflakes across the widescreen FOV.</summary>
    public void EmitPrecipitation(GpuSpriteVertexBuffer dst, in InterpolatedCameraPose camera, float focalX)
    {
        var weather = session.Geography.Weather.ActiveWeatherCode;

        if (weather != WorldGeography.WeatherRain && weather != WorldGeography.WeatherHeavySnow)
            return;

        var s = MathF.Sin(camera.HeadingRad);
        var c = MathF.Cos(camera.HeadingRad);
        var camRight = new Vec2(c, -s);
        var camFwd = new Vec2(s, c);
        var wideScale = 1f / MathF.Max(0.35f, focalX);
        var baseX = camera.CamX + camFwd.X * WeatherDepth;
        var baseZ = camera.CamZ + camFwd.Y * WeatherDepth;

        if (weather == WorldGeography.WeatherRain)
            EmitRainParticles(dst, baseX, baseZ, camera.EyeUp, camRight, camFwd, wideScale);
        else EmitSnowParticles(dst, baseX, baseZ, camera.EyeUp, camRight, camFwd, wideScale);
    }

    private void EmitRainParticles(
        GpuSpriteVertexBuffer dst,
        float baseX,
        float baseZ,
        float eyeUp,
        Vec2 camRight,
        Vec2 camFwd,
        float wideScale)
    {
        var drops = skyEffects.Weather.RainDrops;
        var flags = GpuSpriteVertex.FlagFullbright
            | GpuSpriteVertex.FlagNoFogFade
            | GpuSpriteVertex.FlagSolidColor
            | ((uint)LevelSkyConstants.RainPixelColor << 16);

        for (var i = 0; i < drops.Length; i++)
        {
            ref readonly var d = ref drops[i];

            if (!d.HasDrawPosition)
                continue;

            var lx = ((short)d.DrawX - 160f) * wideScale * WeatherPixelScale;
            var ly = (LevelRenderConstants.DefaultHorizonY - (short)d.DrawY) * WeatherPixelScale;
            var halfW = WeatherPixelScale * 0.45f;
            var streakH = WeatherPixelScale * 5.5f;
            dst.AddBillboard(
                (baseX + camRight.X * lx, baseZ + camRight.Y * lx),
                eyeUp + ly - streakH,
                eyeUp + ly,
                halfW,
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

    private void EmitSnowParticles(
        GpuSpriteVertexBuffer dst,
        float baseX,
        float baseZ,
        float eyeUp,
        Vec2 camRight,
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

            var lx = ((short)f.DrawX - 160f) * wideScale * WeatherPixelScale;
            var ly = (LevelRenderConstants.DefaultHorizonY - (short)f.DrawY) * WeatherPixelScale;
            var r = WeatherPixelScale * (f.IsLarge ? 1.1f : 0.65f);
            dst.AddBillboard(
                (baseX + camRight.X * lx, baseZ + camRight.Y * lx),
                eyeUp + ly - r,
                eyeUp + ly + r,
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
