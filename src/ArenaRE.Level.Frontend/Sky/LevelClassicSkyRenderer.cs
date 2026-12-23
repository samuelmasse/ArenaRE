namespace ArenaRE;

/// <summary>Facade coordinating classic sky palettes, celestials, horizon panoramas, precipitation, lightning, and hurt effects.</summary>
[Level]
public class LevelClassicSkyRenderer(
    WorldSession session,
    LevelSkyState state,
    LevelSkyEffectState effects,
    LevelSkyPaletteController palette,
    LevelSkyCelestialRenderer celestials,
    LevelSkyHorizonRenderer horizon,
    LevelSkyWeatherRenderer weather,
    LevelSkyHurtRenderer hurt)
{
    /// <summary>Gets the active slanted-roll screen shake offset applied on presentation.</summary>
    public short ActiveShakeOffset => session.State.Carryover.Render.HurtViewBobOffset;

    /// <summary>Gets whether an active combat hurt-shake table is overriding view shake on the current frame.</summary>
    public bool IsHurtShakeActive => hurt.IsHurtShakeActive;

    /// <summary>Gets or sets whether dynamic precipitation and lightning stepping is suppressed for static preview renders.</summary>
    public bool SuppressDynamicWeatherStep
    {
        get => effects.Lightning.SuppressDynamicStep;
        set => effects.Lightning.SuppressDynamicStep = value;
    }

    /// <summary>Gets or sets the F3 hurt-display mode (0 normal roll, 1 severe roll, 2 cross hatch, 3 off).</summary>
    public int HurtDisplayMode
    {
        get => effects.Hurt.HurtDisplayMode;
        set => effects.Hurt.HurtDisplayMode = Math.Clamp(value, LevelSkyConstants.HurtModeNormalRoll, LevelSkyConstants.HurtModeOff);
    }

    /// <summary>Cycles the hurt-display mode through Normal roll, Severe roll, and Cross hatch, returning the HUD status label.</summary>
    public string CycleHurtDisplayMode()
    {
        palette.EnsureExeTablesLoaded();
        return hurt.CycleHurtDisplayMode();
    }

    /// <summary>Loads the active sky color table into the wraparound buffer and updates palette slots 1..8.</summary>
    public void UpdateSkyColors(ClassicFramebuffer? fb) => palette.UpdateSkyColors(fb);

    /// <summary>Updates outdoor sky palette slots, sky shade level, daylight flag, and street-lamp glow.</summary>
    public void UpdateOutdoorLight(ClassicFramebuffer? fb)
    {
        var prevLight = state.Palette.SkyLightLevel;
        var prevFullDay = state.Palette.IsFullDaylight;
        palette.UpdateOutdoorLight(fb);

        if ((state.Palette.SkyLightLevel != prevLight || state.Palette.IsFullDaylight != prevFullDay)
            && session.Geography.Weather.ActiveWeatherCode == WorldGeography.WeatherClear
            && session.Clock.SkyDay != state.AreaSync.LastSkyDay)
        {
            horizon.RebuildSkyObjects();
            state.AreaSync.LastSkyDay = session.Clock.SkyDay;
        }
    }

    /// <summary>Rebuilds distant volcano, climate horizon mountains, and clear-weather clouds.</summary>
    public void RebuildSkyObjects() => horizon.RebuildSkyObjects();

    /// <summary>Synchronizes the animated near-volcano frame counter to the active classic frame index.</summary>
    public void SetVolcanoFrameCounter(uint frameCounter) => state.Volcano.VolcanoFrameCounter = frameCounter;

    /// <summary>Rebuilds outdoor volcano, mountains, and clouds when outdoors, or applies the default palette indoors.</summary>
    public bool PrepareAreaSkyOrPalette(ClassicFramebuffer? fb) => PrepareAreaSkyOrPalette(fb, true);

    /// <summary>Rebuilds outdoor volcano, mountains, and clouds, optionally seeding precipitation particles.</summary>
    public bool PrepareAreaSkyOrPalette(ClassicFramebuffer? fb, bool initWeatherDrops)
    {
        palette.EnsureExeTablesLoaded();
        state.Horizon.MountainCount = 0;
        state.Horizon.CloudCount = 0;
        var isWilderness = session.Geography.Location.AreaKind == ArenaAreaKind.Wilderness;

        if (isWilderness || palette.IsOutdoorArea)
        {
            RecordSyncedAreaKeys();
            horizon.SyncLocationGeoMetrics();
            celestials.LoadSkyGraphics();
            horizon.RebuildSkyObjects();

            if (initWeatherDrops)
                weather.InitWeatherDrops();

            return true;
        }

        RecordSyncedAreaKeys();
        palette.ApplyDefaultIndoorPalette(fb);

        if (initWeatherDrops)
            weather.InitWeatherDrops();

        return false;
    }

    /// <summary>Reseeds heavy-snow drops or clears rain streaks to match interface-bar rebuild weather resets.</summary>
    public void ResetWeatherDrops() => weather.InitWeatherDrops();

    /// <summary>Advances precipitation particles, thunderstorm lightning, volcano animation, and hurt-shake ticks.</summary>
    public void StepWeather(double deltaSeconds)
    {
        palette.EnsureExeTablesLoaded();
        EnsureAreaInitialized(null);
        hurt.SyncMotorHurtFlash();

        if (deltaSeconds <= 0.0)
            return;

        effects.Weather.WeatherTickAccumulator += Math.Min(deltaSeconds, 0.25);

        while (effects.Weather.WeatherTickAccumulator >= WorldClock.SecondsPerPitTick)
        {
            effects.Weather.WeatherTickAccumulator -= WorldClock.SecondsPerPitTick;
            state.Volcano.VolcanoFrameCounter++;
            hurt.StepHurtFlashTick();
            effects.Hurt.HurtSteppedThisWeatherTick = true;

            if (palette.IsOutdoorArea)
                weather.StepOutdoorWeatherTick();
        }
    }

    /// <summary>Renders the outdoor sky gradient, celestials, volcano, clouds, mountains, and lightning.</summary>
    public void RenderSkyAndHorizon(ClassicFramebuffer fb, int horizonY) => RenderSkyAndHorizon(fb, horizonY, false);

    /// <summary>Renders the outdoor sky and horizon, optionally omitting sky gradient and celestials on stale-fog frame 0.</summary>
    public void RenderSkyAndHorizon(ClassicFramebuffer fb, int horizonY, bool suppressSkyGradient) =>
        RenderSkyAndHorizon(fb, horizonY, suppressSkyGradient, false);

    /// <summary>Renders the outdoor sky and horizon, optionally deferring outdoor light steps after initial load.</summary>
    public void RenderSkyAndHorizon(
        ClassicFramebuffer fb,
        int horizonY,
        bool suppressSkyGradient,
        bool deferOutdoorLight) =>
        RenderSkyAndHorizon(fb, horizonY, suppressSkyGradient, deferOutdoorLight, false);

    /// <summary>Renders the outdoor sky and horizon with optional sky-gradient suppression and draw-page preservation.</summary>
    public void RenderSkyAndHorizon(
        ClassicFramebuffer fb,
        int horizonY,
        bool suppressSkyGradient,
        bool deferOutdoorLight,
        bool preserveDrawPageOnSuppress)
    {
        palette.EnsureExeTablesLoaded();
        EnsureAreaInitialized(fb);
        var clampedHorizon = Math.Clamp(horizonY, 0, ClassicFramebuffer.Height);

        if (!palette.IsOutdoorArea)
            return;

        var isInitialSkyFrame = state.Palette.SkyPaletteWindow == 0xFFFF;
        palette.UpdateSkyColors(fb);

        if (!deferOutdoorLight || isInitialSkyFrame)
            UpdateOutdoorLight(fb);

        if (palette.EvaluateFogActive())
        {
            LevelSkyMath.FillSkyRect(fb, 0, 0, LevelSkyConstants.ScreenWidth, clampedHorizon, palette.FogFillColor);
            return;
        }

        if (suppressSkyGradient)
        {
            if (!preserveDrawPageOnSuppress)
                LevelSkyMath.FillSkyRect(fb, 0, 0, LevelSkyConstants.ScreenWidth, clampedHorizon, 0);
        }
        else
        {
            palette.DrawSkyGradient(fb, clampedHorizon);
            celestials.DrawCelestialBodies(fb, clampedHorizon);
        }

        horizon.DrawVolcano(fb, clampedHorizon);
        horizon.DrawSkyObjects(fb, true, clampedHorizon);
        horizon.DrawSkyObjects(fb, false, clampedHorizon);

        if (!effects.Lightning.SuppressDynamicStep)
            weather.DrawLightningOverlay(fb, clampedHorizon);
    }

    /// <summary>Renders active outdoor rain streaks or drifting snowflakes onto the 320x147 viewport.</summary>
    public void RenderWeatherOverlay(ClassicFramebuffer fb)
    {
        palette.EnsureExeTablesLoaded();
        EnsureAreaInitialized(fb);

        if (palette.IsOutdoorArea && !effects.Lightning.SuppressDynamicStep)
            weather.DrawPrecipitationOverlay(fb);
    }

    /// <summary>Applies active hurt-flash overlay and optional in-place slanted viewport shake.</summary>
    public void ApplyHurtAndShake(ClassicFramebuffer fb, bool applyShake)
    {
        palette.EnsureExeTablesLoaded();
        hurt.ApplyHurtAndShake(fb, applyShake);
    }

    private void EnsureAreaInitialized(ClassicFramebuffer? fb)
    {
        var geo = session.Geography;
        var areaChanged = geo.Location.AreaKind != state.AreaSync.LastAreaKind
            || geo.Location.ProvinceIndex != state.AreaSync.LastProvinceIndex
            || geo.Location.LocationId != state.AreaSync.LastLocationId
            || geo.Location.LocationSeed != state.AreaSync.LastLocationSeed
            || geo.Weather.ClimateCode != state.AreaSync.LastClimateCode;
        var skyObjectsChanged = areaChanged
            || geo.Weather.ActiveWeatherCode != state.AreaSync.LastSkyWeatherCode;

        if (!skyObjectsChanged)
            return;

        if (areaChanged)
        {
            effects.Lightning.BoltFrameIndex = -1;
            effects.Lightning.RenderedBoltFrameIndex = -2;
            effects.Lightning.PendingThunderSound = false;
            palette.ResetSkyState(fb);
        }

        PrepareAreaSkyOrPalette(fb);
    }

    private void RecordSyncedAreaKeys()
    {
        var geo = session.Geography;
        state.AreaSync.LastAreaKind = geo.Location.AreaKind;
        state.AreaSync.LastProvinceIndex = geo.Location.ProvinceIndex;
        state.AreaSync.LastLocationId = geo.Location.LocationId;
        state.AreaSync.LastLocationSeed = geo.Location.LocationSeed;
        state.AreaSync.LastClimateCode = geo.Weather.ClimateCode;
        state.AreaSync.LastSkyWeatherCode = geo.Weather.ActiveWeatherCode;
        state.AreaSync.LastSkyDay = session.Clock.SkyDay;
    }
}
