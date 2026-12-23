namespace ArenaRE;

/// <summary>Manages outdoor sky palette ramps, twilight street-lamp glow, fog checks, and band-dithered sky gradients.</summary>
[Level]
public class LevelSkyPaletteController(
    AppArenaContent content,
    AppAssetCache assets,
    WorldSession session,
    LevelVoxelGrid grid,
    LevelSkyState state,
    LevelSkyEffectState effects,
    LevelLightState lightState)
{
    /// <summary>Gets whether the active area is outdoors with sky rendering enabled.</summary>
    public bool IsOutdoorArea =>
        grid.Meta.IsOutdoorSky
        || !grid.Meta.HasCeiling
        || session.Geography.Location.AreaKind is ArenaAreaKind.City or ArenaAreaKind.Wilderness;

    /// <summary>Gets the active dark or fog horizon fill palette index.</summary>
    public byte FogFillColor => lightState.FogFlags.FogFillColor;

    /// <summary>Gets the active shading row for horizon mountains and clouds (-1 in full daylight, 0..10 otherwise).</summary>
    public int ActiveSkyShadeRow =>
        state.Palette.SkyLightLevel == LevelSkyConstants.FullDayLightLevel ? -1 : (state.Palette.SkyLightLevel >> 8);

    /// <summary>Applies catalog sky motion, projection scales, and precipitation speeds once per level.</summary>
    public void EnsureExeTablesLoaded()
    {
        if (state.AreaSync.ExeTablesLoaded)
            return;

        state.AreaSync.ExeTablesLoaded = true;

        if (!content.IsLoaded)
            return;

        var motion = content.Catalog.Tables.Domains.Media.Renderer.SkyMotion;
        state.Geo.AreaStarSeed = motion.AreaStarSeed;
        state.Clip.ProjScaleX = motion.ProjScale.X;
        state.Clip.ProjScaleY = motion.ProjScale.Y;
        state.Geo.MoonLatitudeOffset = motion.MoonLatitudeOffset;
        effects.Weather.Speeds.RainSpeedSlow = motion.RainSpeeds.X;
        effects.Weather.Speeds.RainSpeedMid = motion.RainSpeeds.Y;
        effects.Weather.Speeds.RainSpeedFast = motion.RainSpeeds.Z;
        effects.Weather.Speeds.SnowSpeedSlow = motion.SnowSpeeds.X;
        effects.Weather.Speeds.SnowSpeedMid = motion.SnowSpeeds.Y;
        effects.Weather.Speeds.SnowSpeedFast = motion.SnowSpeeds.Z;
    }

    /// <summary>Returns whether outdoor or level fog currently suppresses the sky gradient and horizon backdrops.</summary>
    public bool EvaluateFogActive()
    {
        if (grid.Meta.HasFog || session.State.Carryover.Render.CarriedLevelFogFlags != 0)
            return true;

        if (!IsOutdoorArea)
            return false;

        var skyTime = (ushort)Math.Clamp(session.Clock.SkyTime, 0, 1023);
        return session.Geography.Weather.IsOutdoorFog
            && skyTime >= LevelSkyConstants.SunriseSkyTime
            && skyTime <= LevelSkyConstants.SunsetSkyTime;
    }

    /// <summary>Applies the default world palette when entering an indoor area.</summary>
    public void ApplyDefaultIndoorPalette(ClassicFramebuffer? fb)
    {
        if (fb == null || !content.IsLoaded)
            return;

        var defaultPal = content.Catalog.Tables.Domains.Media.Renderer.Lighting.DefaultPaletteName;

        if (string.IsNullOrEmpty(defaultPal))
            return;

        var pal = assets.TryGetPalette(defaultPal);

        if (pal != null)
            fb.SetPalette(pal);

        if (lightState.IsFogActive && lightState.FogFlags.FogFillColor == LevelLightConstants.FogFillColorValue)
        {
            fb.SetPaletteEntryRgb6(
                LevelLightConstants.LampPaletteIndex,
                LevelLightConstants.FogLampColor.R,
                LevelLightConstants.FogLampColor.G,
                LevelLightConstants.FogLampColor.B);
        }
    }

    /// <summary>Invalidates sky palette, dither, and light caches and reloads the active sky color table.</summary>
    public void ResetSkyState(ClassicFramebuffer? fb)
    {
        EnsureExeTablesLoaded();
        state.Palette.SkyColorsLoadedMode = -1;
        state.Palette.SkyDitherLoadedMode = -1;
        state.Palette.SkyPaletteWindow = 0xFFFF;
        state.Palette.SkyLightLevel = LevelSkyConstants.FullDayLightLevel;
        state.Palette.IsFullDaylight = false;
        UpdateSkyColors(fb);
    }

    /// <summary>Loads the clear or dreary sky color table into the wraparound buffer and uploads palette slots 1..8.</summary>
    public void UpdateSkyColors(ClassicFramebuffer? fb)
    {
        if (!IsOutdoorArea)
            return;

        EnsureExeTablesLoaded();
        var targetMode = session.Geography.Weather.ActiveWeatherCode == WorldGeography.WeatherClear ? 0 : 1;

        if (state.Palette.SkyColorsLoadedMode != targetMode)
            LoadSkyColorRamp(targetMode);

        var windowOff = state.Palette.SkyPaletteWindow == 0xFFFF ? ComputeSkyPaletteWindow() : state.Palette.SkyPaletteWindow;

        if (fb != null)
            UploadSkyPaletteWindow(fb, windowOff);
    }

    /// <summary>Computes the current sky palette window from solar time, updates palette slots 1..8, and selects dither image.</summary>
    public ushort UpdateSkyStep(ClassicFramebuffer? fb)
    {
        EnsureExeTablesLoaded();
        var window = ComputeSkyPaletteWindow();

        if (state.Palette.SkyPaletteWindow != window)
            state.Palette.SkyPaletteWindow = window;

        if (fb != null)
            UploadSkyPaletteWindow(fb, window);

        var skyTime = (ushort)Math.Clamp(session.Clock.SkyTime, 0, 1023);
        var ditherMode = skyTime < LevelSkyConstants.NoonSkyTime ? 0 : 1;

        if (state.Palette.SkyDitherLoadedMode != ditherMode)
        {
            state.Palette.SkyDitherLoadedMode = ditherMode;

            if (content.IsLoaded)
            {
                var lighting = content.Catalog.Tables.Domains.Media.Renderer.Lighting;
                var ditherName = ditherMode == 0 ? lighting.DitherMorningName : lighting.DitherAfternoonName;
                state.Palette.ActiveDitherImage = !string.IsNullOrEmpty(ditherName) ? assets.TryGetImage(ditherName) : null;
            }
        }

        return window;
    }

    /// <summary>Updates the outdoor sky palette window, twilight/night sky shade level, daylight flag, and lamp color.</summary>
    public void UpdateOutdoorLight(ClassicFramebuffer? fb)
    {
        EnsureExeTablesLoaded();

        if (!IsOutdoorArea)
        {
            state.Palette.IsFullDaylight = false;
            return;
        }

        UpdateSkyStep(fb);
        var skyTime = (ushort)Math.Clamp(session.Clock.SkyTime, 0, 1023);

        if (skyTime < LevelSkyConstants.SunriseSkyTime || skyTime > LevelSkyConstants.SunsetSkyTime)
        {
            ApplyNightOutdoorLight(fb);
            return;
        }

        if (skyTime < LevelSkyConstants.DayStartSkyTime || skyTime > LevelSkyConstants.DayEndSkyTime)
        {
            ApplyTwilightOutdoorLight(fb, skyTime);
            return;
        }

        state.Palette.SkyLightLevel = LevelSkyConstants.FullDayLightLevel;

        if (!state.Palette.IsFullDaylight)
        {
            state.Palette.IsFullDaylight = true;
            var isFog = session.Geography.Weather.IsOutdoorFog;
            fb?.SetPaletteEntryRgb6(
                LevelSkyConstants.StreetLampPaletteIndex,
                isFog ? (byte)0x22 : (byte)0x00,
                isFog ? (byte)0x22 : (byte)0x00,
                isFog ? (byte)0x25 : (byte)0x00);
        }
    }

    /// <summary>Tiles the active 8x100 vertical band dither pattern across the sky region above <paramref name="horizonY"/>.</summary>
    public void DrawSkyGradient(ClassicFramebuffer fb, int horizonY)
    {
        if (state.Palette.SkyDitherLoadedMode < 0)
            UpdateSkyStep(fb);

        var top = Math.Clamp(state.Clip.ClipTop, 0, ClassicFramebuffer.Height);
        var clampedHorizon = Math.Clamp(horizonY, top, ClassicFramebuffer.Height);
        var rowCount = clampedHorizon - top;

        if (rowCount <= 0)
            return;

        var left = Math.Clamp(state.Clip.ClipLeft, 0, LevelSkyConstants.DefaultClipRight);
        var right = Math.Clamp(state.Clip.ClipRight, left, LevelSkyConstants.DefaultClipRight);
        var widthPx = right - left + 1;
        var ditherImg = state.Palette.ActiveDitherImage;
        ReadOnlySpan<byte> ditherSrc = ditherImg != null ? ditherImg.Pixels : [];
        var pixels = fb.Pixels;
        var startGradRow = LevelSkyConstants.DitherRowCount - rowCount;

        for (var rowIdx = 0; rowIdx < rowCount; rowIdx++)
        {
            var gradRow = Math.Clamp(startGradRow + rowIdx, 0, LevelSkyConstants.DitherRowCount - 1);
            var gradOff = gradRow * LevelSkyConstants.DitherRowStride;
            var dstRow = (top + rowIdx) * LevelSkyConstants.ScreenWidth + left;
            TileDitherRow(pixels, dstRow, widthPx, ditherSrc, gradOff);
        }
    }

    /// <summary>Checks whether all three RGB6 channels under <c>(posX, posY)</c> are dark enough to reveal stars.</summary>
    public bool IsSkyPixelDark(ClassicFramebuffer fb, ushort posX, ushort posY, out int fbOff)
    {
        var px = (short)posX;
        var py = (short)posY;

        if ((uint)px >= LevelSkyConstants.ScreenWidth || (uint)py >= ClassicFramebuffer.Height)
        {
            fbOff = 0;
            return false;
        }

        fbOff = py * LevelSkyConstants.ScreenWidth + px;
        var pixelIndex = fb.Pixels[fbOff];
        var windowOff = state.Palette.SkyPaletteWindow == 0xFFFF ? 0 : state.Palette.SkyPaletteWindow;
        var colorOff = pixelIndex * 3 + windowOff;
        var buf = state.Palette.SkyColorsBuf;

        if ((uint)(colorOff + 2) >= (uint)buf.Length)
            return false;

        return buf[colorOff] < LevelSkyConstants.DarkSkyChannelLimit
            && buf[colorOff + 1] < LevelSkyConstants.DarkSkyChannelLimit
            && buf[colorOff + 2] < LevelSkyConstants.DarkSkyChannelLimit;
    }

    private void LoadSkyColorRamp(int targetMode)
    {
        state.Palette.SkyColorsLoadedMode = targetMode;

        if (content.IsLoaded)
        {
            var skyAssets = content.Catalog.Tables.Domains.Media.Renderer.SkyAssets;
            var colName = targetMode == 0 ? skyAssets.DaytimeSky : skyAssets.DrearySky;
            var pal = assets.TryGetPalette(colName);

            if (pal != null)
                pal.Rgb6.CopyTo(state.Palette.SkyColorsBuf.AsSpan(0, LevelSkyConstants.SkyColorTableBytes));
        }

        state.Palette.SkyColorsBuf.AsSpan(0, LevelSkyConstants.SkyColorWrapBytes)
            .CopyTo(state.Palette.SkyColorsBuf.AsSpan(LevelSkyConstants.SkyColorTableBytes, LevelSkyConstants.SkyColorWrapBytes));
    }

    private void ApplyNightOutdoorLight(ClassicFramebuffer? fb)
    {
        state.Palette.IsFullDaylight = false;

        if (state.Palette.SkyLightLevel == LevelSkyConstants.NightLightLevel)
            return;

        state.Palette.SkyLightLevel = LevelSkyConstants.NightLightLevel;
        fb?.SetPaletteEntryRgb6(LevelSkyConstants.StreetLampPaletteIndex, 0x3F, 0x29, 0x00);
    }

    private void ApplyTwilightOutdoorLight(ClassicFramebuffer? fb, ushort skyTime)
    {
        var isDusk = skyTime > LevelSkyConstants.DayEndSkyTime;
        state.Palette.IsFullDaylight = false;
        var stepIndex = Math.Clamp(
            isDusk ? (LevelSkyConstants.SunsetSkyTime - skyTime) : (skyTime - LevelSkyConstants.SunriseSkyTime),
            0,
            15);

        if (!content.IsLoaded)
            return;

        var lighting = content.Catalog.Tables.Domains.Media.Renderer.Lighting;
        var level = lighting.TwilightLightLevels[stepIndex];

        if (level == state.Palette.SkyLightLevel)
            return;

        state.Palette.SkyLightLevel = level;
        var rgbOff = stepIndex * 3;
        fb?.SetPaletteEntryRgb6(
            LevelSkyConstants.StreetLampPaletteIndex,
            lighting.TwilightLampRgb6[rgbOff],
            lighting.TwilightLampRgb6[rgbOff + 1],
            lighting.TwilightLampRgb6[rgbOff + 2]);
    }

    private ushort ComputeSkyPaletteWindow()
    {
        var skyTime = (ushort)Math.Clamp(session.Clock.SkyTime, 0, 1023);

        if (skyTime > LevelSkyConstants.SunriseSkyTime && skyTime < LevelSkyConstants.SunsetSkyTime)
            return (ushort)(((skyTime - LevelSkyConstants.SunriseSkyTime) >> 1) * 3);

        return 0;
    }

    private void UploadSkyPaletteWindow(ClassicFramebuffer fb, ushort windowOffset)
    {
        var baseOff = Math.Min((int)windowOffset, LevelSkyConstants.SkyColorTableBytes);
        var buf = state.Palette.SkyColorsBuf;

        for (var i = 0; i < LevelSkyConstants.SkyPaletteEntryCount; i++)
        {
            var src = baseOff + i * 3;
            fb.SetPaletteEntryRgb6(LevelSkyConstants.SkyPaletteStartIndex + i, buf[src], buf[src + 1], buf[src + 2]);
        }
    }

    private static void TileDitherRow(Span<byte> pixels, int dstRow, int widthPx, ReadOnlySpan<byte> ditherSrc, int gradOff)
    {
        var col = 0;

        while (col + 8 <= widthPx)
        {
            pixels[dstRow + col] = ditherSrc[gradOff];
            pixels[dstRow + col + 1] = ditherSrc[gradOff + 1];
            pixels[dstRow + col + 2] = ditherSrc[gradOff + 2];
            pixels[dstRow + col + 3] = ditherSrc[gradOff + 3];
            pixels[dstRow + col + 4] = ditherSrc[gradOff + 4];
            pixels[dstRow + col + 5] = ditherSrc[gradOff + 5];
            pixels[dstRow + col + 6] = ditherSrc[gradOff + 6];
            pixels[dstRow + col + 7] = ditherSrc[gradOff + 7];
            col += 8;
        }

        while (col < widthPx)
        {
            pixels[dstRow + col] = ditherSrc[gradOff + (col & 7)];
            col++;
        }
    }
}
