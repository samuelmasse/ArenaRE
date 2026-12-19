namespace ArenaRE;

/// <summary>Simulates and renders outdoor rain streaks, drifting snowflakes, and thunderstorm lightning overlays.</summary>
[Level]
public class LevelSkyWeatherRenderer(
    WorldSession session,
    LevelSkyState state,
    LevelSkyEffectState effects,
    LevelSkyLightningRenderer lightning)
{
    /// <summary>Seeds snowflakes across the viewport for heavy snow or clears raindrop slots for respawn.</summary>
    public void InitWeatherDrops()
    {
        var weather = session.Geography.Weather.ActiveWeatherCode;
        effects.Weather.InitializedWeatherCode = weather;
        effects.Weather.HasSteppedRain = false;
        effects.Weather.HasSteppedSnow = false;
        var rng = session.Rng;

        if (weather != WorldGeography.WeatherHeavySnow)
        {
            effects.Weather.RainDrops.AsSpan().Clear();
            return;
        }

        var fullScreenBottom = (ushort)(ClassicFramebuffer.Height - 1);
        var spanY = (ushort)((ushort)(fullScreenBottom - state.Clip.ClipTop) - LevelSkyConstants.WeatherBottomInset);
        var spanX = (ushort)(state.Clip.ClipRight - state.Clip.ClipLeft);

        if (spanX == 0 || spanY == 0)
            return;

        var flakes = effects.Weather.SnowFlakes;

        for (var i = 0; i < LevelSkyConstants.SnowParticleCount; i++)
        {
            var posY = (ushort)((rng.Next() % spanY) + state.Clip.ClipTop);
            var posX = (ushort)((rng.Next() % spanX) + state.Clip.ClipLeft);
            var drift = (rng.Next() & 0x0020u) != 0 ? LevelSkyConstants.NegTwo : (ushort)2;
            var remaining = LevelSkyConstants.SnowParticleCount - i;
            flakes[i] = new()
            {
                X = posX,
                Y = posY,
                DrawX = posX,
                DrawY = posY,
                Drift = drift,
                IsLarge = remaining >= LevelSkyConstants.SnowBandMidMin,
                HasDrawPosition = true,
            };
        }
    }

    /// <summary>Advances one outdoor weather PIT tick for rain, snow, and thunderstorm lightning.</summary>
    public void StepOutdoorWeatherTick()
    {
        var weather = session.Geography.Weather.ActiveWeatherCode;

        if (weather == WorldGeography.WeatherRain)
            StepRainDrops();
        else if (weather == WorldGeography.WeatherHeavySnow)
            StepSnowFlakes();

        lightning.StepLightningTick();
    }

    /// <summary>Draws any active thunderstorm sky flash and horizon bolt sprite.</summary>
    public void DrawLightningOverlay(ClassicFramebuffer fb, int horizonY) => lightning.DrawLightningOverlay(fb, horizonY);

    /// <summary>Draws active rain streaks or drifting snowflakes onto the 320x147 viewport.</summary>
    public void DrawPrecipitationOverlay(ClassicFramebuffer fb)
    {
        var weather = session.Geography.Weather.ActiveWeatherCode;

        if (weather != effects.Weather.InitializedWeatherCode)
            InitWeatherDrops();

        if (weather == WorldGeography.WeatherRain)
        {
            if (!effects.Weather.HasSteppedRain)
                StepRainDrops();

            DrawRainOverlay(fb);
            effects.Weather.HasSteppedRain = false;
        }
        else if (weather == WorldGeography.WeatherHeavySnow)
        {
            if (!effects.Weather.HasSteppedSnow)
                StepSnowFlakes();

            DrawSnowOverlay(fb);
            effects.Weather.HasSteppedSnow = false;
        }
    }

    private void StepRainDrops()
    {
        if (effects.Weather.InitializedWeatherCode != WorldGeography.WeatherRain)
            InitWeatherDrops();

        var minX = (ushort)(state.Clip.ClipLeft + LevelSkyConstants.RainMarginPx);
        var maxY = (ushort)(state.Clip.ClipBottom - LevelSkyConstants.RainMarginPx);
        var activeSpeed = effects.Weather.Speeds.RainSpeedFast;
        var drops = effects.Weather.RainDrops;

        for (var i = 0; i < LevelSkyConstants.RainParticleCount; i++)
        {
            StepSingleRainDrop(ref drops[i], minX, maxY, activeSpeed);
            var remaining = LevelSkyConstants.RainParticleCount - i;

            if (remaining >= LevelSkyConstants.RainBandFastMin)
                activeSpeed = effects.Weather.Speeds.RainSpeedFast;
            else if (remaining >= LevelSkyConstants.RainBandMidMin)
                activeSpeed = effects.Weather.Speeds.RainSpeedMid;
            else activeSpeed = effects.Weather.Speeds.RainSpeedSlow;
        }

        effects.Weather.HasSteppedRain = true;
    }

    private void StepSingleRainDrop(ref RainDropState drop, ushort minX, ushort maxY, ushort activeSpeed)
    {
        var respawns = 0;

        while (true)
        {
            if (drop.X > minX && drop.Y < maxY)
            {
                drop.DrawX = drop.X;
                drop.DrawY = drop.Y;
                drop.HasDrawPosition = true;
                drop.Y = (ushort)(drop.Y + activeSpeed);
                drop.X = (ushort)(drop.X - (ushort)(activeSpeed >> 1));
                return;
            }

            if (respawns >= LevelSkyConstants.MaxPrecipRespawns || !TryRespawnRainDrop(ref drop))
            {
                drop.HasDrawPosition = false;
                return;
            }

            respawns++;
        }
    }

    private bool TryRespawnRainDrop(ref RainDropState drop)
    {
        var clipLeft = (ushort)state.Clip.ClipLeft;
        var clipTop = (ushort)state.Clip.ClipTop;
        var clipRight = (ushort)state.Clip.ClipRight;
        var clipBottom = (ushort)state.Clip.ClipBottom;
        var roll = session.Rng.Next();

        if ((roll & 0x0040u) != 0)
        {
            var spanY = (ushort)((ushort)(clipBottom - clipTop) - LevelSkyConstants.WeatherBottomInset);

            if (spanY == 0)
                return false;

            drop.Y = (ushort)(roll % spanY);
            drop.X = clipRight;
            return true;
        }

        var spanX = (ushort)(clipRight - clipLeft);

        if (spanX == 0)
            return false;

        drop.X = (ushort)((roll % spanX) + clipLeft);
        drop.Y = clipTop;
        return true;
    }

    private void DrawRainOverlay(ClassicFramebuffer fb)
    {
        var pixels = fb.Pixels;
        var maxPixel = Math.Min(ClassicFramebuffer.PixelCount, (state.Clip.ClipBottom + 1) * LevelSkyConstants.ScreenWidth);
        var drops = effects.Weather.RainDrops;
        var offsets = LevelSkyConstants.RainStreakOffsets;

        for (var i = 0; i < LevelSkyConstants.RainParticleCount; i++)
        {
            ref readonly var drop = ref drops[i];

            if (!drop.HasDrawPosition)
                continue;

            var baseOff = (ushort)(drop.DrawY * LevelSkyConstants.ScreenWidth + drop.DrawX);

            for (var s = 0; s < offsets.Length; s++)
            {
                var pxOff = (ushort)(baseOff + offsets[s]);

                if (pxOff < (uint)maxPixel)
                    pixels[pxOff] = LevelSkyConstants.RainPixelColor;
            }
        }
    }

    private void StepSnowFlakes()
    {
        if (effects.Weather.InitializedWeatherCode != WorldGeography.WeatherHeavySnow)
            InitWeatherDrops();

        var bottomLimit = (ushort)(state.Clip.ClipBottom - LevelSkyConstants.SnowBottomMarginPx);
        var flakes = effects.Weather.SnowFlakes;

        for (var i = 0; i < LevelSkyConstants.SnowParticleCount; i++)
            StepSingleSnowFlake(ref flakes[i], (ushort)(LevelSkyConstants.SnowParticleCount - i), bottomLimit);

        effects.Weather.HasSteppedSnow = true;
    }

    private void StepSingleSnowFlake(ref SnowFlakeState flake, ushort bandSelector, ushort bottomLimit)
    {
        var clipLeft = (ushort)state.Clip.ClipLeft;
        var clipTop = (ushort)state.Clip.ClipTop;
        var clipRight = (ushort)state.Clip.ClipRight;
        var rng = session.Rng;
        var respawns = 0;

        while (true)
        {
            if (flake.X <= clipLeft || flake.X >= clipRight || flake.Y >= bottomLimit)
            {
                var roll = rng.Next();
                flake.Drift = (roll & 0x0020u) != 0 ? LevelSkyConstants.NegTwo : (ushort)2;
                var viewWidth = (ushort)(clipRight - clipLeft);

                if (viewWidth <= 1 || clipTop >= bottomLimit || respawns >= LevelSkyConstants.MaxPrecipRespawns)
                {
                    flake.HasDrawPosition = false;
                    return;
                }

                flake.X = (ushort)((roll % viewWidth) + clipLeft);
                flake.Y = clipTop;
                respawns++;
                bandSelector = viewWidth;
                continue;
            }

            flake.DrawX = flake.X;
            flake.DrawY = flake.Y;
            flake.HasDrawPosition = true;
            var fallSpeed = ResolveSnowFallSpeed(bandSelector, out flake.IsLarge);
            var drift = flake.Drift;

            if (rng.Next() < LevelSkyConstants.SnowDriftFlipThreshold)
                drift = (ushort)(0u - drift);

            flake.X = (ushort)(flake.X + drift);
            flake.Y = (ushort)(flake.Y + fallSpeed);
            return;
        }
    }

    private ushort ResolveSnowFallSpeed(ushort bandSelector, out bool isLarge)
    {
        if (bandSelector >= LevelSkyConstants.SnowBandLargeMin)
        {
            isLarge = true;
            return effects.Weather.Speeds.SnowSpeedFast;
        }

        if (bandSelector >= LevelSkyConstants.SnowBandMidMin)
        {
            isLarge = true;
            return effects.Weather.Speeds.SnowSpeedMid;
        }

        isLarge = false;
        return effects.Weather.Speeds.SnowSpeedSlow;
    }

    private void DrawSnowOverlay(ClassicFramebuffer fb)
    {
        var pixels = fb.Pixels;
        var maxPixel = Math.Min(ClassicFramebuffer.PixelCount, (state.Clip.ClipBottom + 1) * LevelSkyConstants.ScreenWidth);
        var flakes = effects.Weather.SnowFlakes;

        for (var i = 0; i < LevelSkyConstants.SnowParticleCount; i++)
        {
            ref readonly var flake = ref flakes[i];

            if (!flake.HasDrawPosition)
                continue;

            var baseOff = (ushort)(flake.DrawY * LevelSkyConstants.ScreenWidth + flake.DrawX);

            if (flake.IsLarge)
            {
                if ((uint)(baseOff + LevelSkyConstants.ScreenWidth + 1) < (uint)maxPixel)
                {
                    pixels[baseOff] = LevelSkyConstants.SnowPixelColor;
                    pixels[baseOff + 1] = LevelSkyConstants.SnowPixelColor;
                    pixels[baseOff + LevelSkyConstants.ScreenWidth] = LevelSkyConstants.SnowPixelColor;
                    pixels[baseOff + LevelSkyConstants.ScreenWidth + 1] = LevelSkyConstants.SnowPixelColor;
                }
            }
            else if ((uint)baseOff < (uint)maxPixel)
            {
                pixels[baseOff] = LevelSkyConstants.SnowPixelColor;
            }
        }
    }
}
