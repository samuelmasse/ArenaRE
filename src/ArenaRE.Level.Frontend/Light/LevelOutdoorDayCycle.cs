namespace ArenaRE;

/// <summary>Drives level lighting lifecycle, 24-hour outdoor daylight/twilight ramp, street-lamp switching, and fog transitions.</summary>
[Level]
public class LevelOutdoorDayCycle(
    WorldSession session,
    LevelVoxelGrid grid,
    LevelPlayerMotor motor,
    LevelLightState state,
    LevelLightTableLoader tables,
    LevelLightSourcePool sources,
    LevelLightEvaluator evaluator)
{
    private const ushort MapFlagFullDaylight = 0b1000_0000_0000_0000;
    private const ushort GameFlagDayActive = 0b0000_0010_0000_0000;
    private const ushort GameFlagNightActive = 0b0000_0100_0000_0000;

    private bool IsOutdoor => grid.Meta.IsOutdoorSky || grid.Meta.AreaKind is ArenaAreaKind.City or ArenaAreaKind.Wilderness;
    private bool IsWilderness => grid.Meta.AreaKind == ArenaAreaKind.Wilderness;

    /// <summary>Initializes lighting tables, fog flags, static level lights, and outdoor day/night state.</summary>
    public void InitializeForLevel(ClassicFramebuffer? fb, bool usePreScannedStaticLights)
    {
        tables.EnsureTablesInitialized();
        sources.ClearDynamicLights();
        var renderCarry = session.State.Carryover.Render;
        LevelDayCycleHelper.RestoreCarriedLightRowLimits(ref state.Range, renderCarry);
        LevelDayCycleHelper.ResetStateForLevel(
            ref state.DayCycle, ref state.Camera, ref state.Range, ref state.SkyAssets, ref state.FogFlags, renderCarry);
        var hasOutdoorFog = LevelDayCycleHelper.ConfigureInitialFogFlags(
            ref state.FogFlags, renderCarry, grid.Meta.Inf is { Metadata.CeilingTextureId: >= 0 },
            grid.Meta.HasFog, grid.Meta.IsLoadedFromSave, IsOutdoor,
            session.Geography.Weather.IsOutdoorFog, session.Clock.SkyDay);
        session.Clock.FixedSkyNoon = state.FogFlags.LevelFogFlags != 0;

        if (hasOutdoorFog)
            tables.RestoreLightTable(LevelLightConstants.FogFillColorValue, true);
        else tables.ResetLightTableClear(fb, true);

        if (grid.Meta.IsLoadedFromSave || usePreScannedStaticLights)
            sources.LoadStaticLightsOnly();
        else sources.RebuildFlatLights();

        if (IsOutdoor)
            UpdateOutdoorLight(fb);

        sources.UpdatePlayerLightRadius();

        if (IsStartDungeonColdBoot())
            ApplyStartDungeonColdStartState();

        sources.RebuildNearLights(false);
    }

    /// <summary>Advances per-frame player light radius, outdoor lighting, fog transitions, and light caches.</summary>
    public void UpdateFrame(ClassicFramebuffer? fb) => UpdateFrameCore(fb, updateOutdoorLight: true);

    /// <summary>Advances pre-render fog transitions and light caches without stepping outdoor daylight/twilight.</summary>
    public void UpdatePreRenderFrame(ClassicFramebuffer? fb) => UpdateFrameCore(fb, updateOutdoorLight: false);

    /// <summary>Captures fog, light-table, and daylight transition state before an initial world preview render.</summary>
    public FogPreviewSnapshot CaptureFogPreviewState() => LevelDayCycleHelper.CaptureFogPreview(
        in state.FogFlags, in state.Range, in state.DayCycle, state.Tables.ActiveLightTable,
        state.SkyAssets.ActiveLampColor, state.Lists.NearLightCount, session.State.Save.Meta.SavedMapFlags,
        session.State.Carryover.Render, session.Geography.Weather);

    /// <summary>Restores fog, light-table, and daylight transition state captured before an initial world preview render.</summary>
    public void RestoreFogPreviewState(in FogPreviewSnapshot snapshot)
    {
        LevelDayCycleHelper.RestoreFogPreview(
            in snapshot, ref state.FogFlags, ref state.Range, ref state.DayCycle,
            ref state.Tables.ActiveLightTable, ref state.SkyAssets.ActiveLampColor, ref state.Lists.NearLightCount,
            out var savedMapFlags, session.State.Carryover.Render, session.Geography.Weather);
        session.State.Save.Meta.SavedMapFlags = savedMapFlags;
        sources.SyncPlayerLightSlot();
    }

    /// <summary>Resets the cached sky window and uploads the current solar palette slots after a rest dream vision.</summary>
    public void ApplyDreamReturnSkyStep(ClassicFramebuffer? fb)
    {
        state.DayCycle.SkyPaletteWindow = 0xFFFF;
        UpdateSkyStep(fb);
    }

    /// <summary>Updates the sliding 8-entry outdoor sky palette window and half-day sky dither pattern.</summary>
    public SkyStepResult UpdateSkyStep(ClassicFramebuffer? fb)
    {
        tables.EnsureTablesInitialized();
        tables.EnsureSkyColorsLoaded();
        var result = LevelDayCycleHelper.StepSkyWindowAndDither(
            session.Clock.SkyTime & 0x3FF, ref state.DayCycle, ref state.SkyAssets, fb);

        if (result.DitherChanged)
            tables.LoadSkyDitherPattern(result.IsAfternoonDither);

        return result;
    }

    /// <summary>Switches from night to day, extinguishing city street lamps and flagging sky object rebuild.</summary>
    public void DaySwitch()
    {
        state.DayCycle.IsNightSwitchActive = false;
        session.State.Flags.GameFlags = (ushort)((session.State.Flags.GameFlags | GameFlagDayActive) & ~GameFlagNightActive);
        state.Lists.LevelLightCount = 0;

        if (!IsWilderness)
            LevelStreetLampSwitcher.ExtinguishCityStreetLamps(grid);

        state.Range.NearLightCoarseKey = LevelLightState.InvalidKey;
        state.DayCycle.NeedsSkyObjectRebuild = true;
    }

    /// <summary>Switches from day to night once, rebuilding flat lights and igniting city street lamps.</summary>
    public void NightSwitch(ClassicFramebuffer? fb)
    {
        if (state.DayCycle.IsNightSwitchActive && (session.State.Flags.GameFlags & GameFlagNightActive) != 0)
            return;

        tables.ResetLightTableClear(fb);
        state.DayCycle.IsNightSwitchActive = true;
        state.DayCycle.IsDaySwitchActive = false;
        session.State.Flags.GameFlags = (ushort)((session.State.Flags.GameFlags | GameFlagNightActive) & ~GameFlagDayActive);
        sources.RebuildFlatLights();

        if (!IsWilderness)
            LevelStreetLampSwitcher.IgniteCityStreetLamps(grid, ref state.Lists);

        state.Range.NearLightCoarseKey = LevelLightState.InvalidKey;
        motor.ResetWalkAcceleration();
    }

    /// <summary>Updates outdoor per-frame 24-hour lighting for the active sky clock.</summary>
    public void UpdateOutdoorLight(ClassicFramebuffer? fb)
    {
        tables.EnsureTablesInitialized();

        if (!IsOutdoor)
        {
            state.DayCycle.IsFullDaylight = false;
            ResetLightRowLimitsAndSync();
            return;
        }

        UpdateSkyStep(fb);
        var skyTime = session.Clock.SkyTime & 0x3FF;

        if (skyTime < LevelLightConstants.SunriseStartTime || skyTime > LevelLightConstants.SunsetEndTime)
        {
            ApplyNightLight(fb);
            return;
        }

        if (skyTime < LevelLightConstants.DayStartTime || skyTime > LevelLightConstants.DayEndTime)
        {
            ApplyTwilightLight(skyTime, fb);
            return;
        }

        ApplyFullDaylight(fb);
    }

    /// <summary>Steps outdoor and indoor fog state, clamping player radius and activating or clearing <c>FOG.LGT</c>.</summary>
    public bool StepOutdoorFog(ClassicFramebuffer? fb, bool clearHorizonToFog, int horizonY)
    {
        var skyTime = (ushort)Math.Clamp(session.Clock.SkyTime, 0, 1023);
        var wantOutdoorFog = IsOutdoor && session.Geography.Weather.IsOutdoorFog && skyTime is >= 0x0100 and <= 0x0300;
        var wantOverlay = wantOutdoorFog && (session.Clock.SkyDay & 0x08) != 0;
        LevelDayCycleHelper.UpdateOutdoorFogFlags(ref state.FogFlags, wantOutdoorFog, wantOverlay);

        if (state.FogFlags.LevelFogFlags != 0 || wantOutdoorFog)
            return ActivateOutdoorFog(fb, clearHorizonToFog, horizonY);

        return ClearOutdoorFog(fb);
    }

    /// <summary>Computes deterministic distant mountain and cloud counts from location seed and climate.</summary>
    public (int MountainCount, int CloudCount, string MountainVariantPrefix) ComputeSkyObjectLayout() =>
        LevelStreetLampSwitcher.ComputeSkyObjectLayout(session);

    private void UpdateFrameCore(ClassicFramebuffer? fb, bool updateOutdoorLight)
    {
        tables.EnsureTablesInitialized();

        if (IsStartDungeonColdBoot())
        {
            ApplyStartDungeonColdStartState();
            sources.PackMovingLights();
            sources.RebuildNearLights(false);
            return;
        }

        if (state.Camera.StartDungeonColdStartActive)
        {
            state.Camera.StartDungeonColdStartActive = false;
            ResetLightRowLimitsAndSync();
        }

        if (updateOutdoorLight)
        {
            UpdateOutdoorLight(fb);
            sources.UpdatePlayerLightRadius();
        }
        else if (IsWilderness
            && state.DayCycle.IsNightSwitchActive
            && (session.State.Flags.GameFlags & GameFlagNightActive) == 0)
            NightSwitch(fb);

        var renderCarry = session.State.Carryover.Render;

        if (renderCarry.CarriedFogLightRadius)
        {
            if (!motor.Physics.HasFlag(PlayerPhysicsFlags.HasSteppedPhysics))
            {
                state.Range.PlayerLightRadius = LevelLightConstants.FogPlayerLightRadius;
                sources.SyncPlayerLightSlot();
            }
            else renderCarry.CarriedFogLightRadius = false;
        }

        sources.PackMovingLights();
        sources.RebuildNearLights(false);

        if (IsOutdoor)
            StepOutdoorFog(fb, false, LevelRasterConstants.ViewportHeight / 2);
    }

    private bool ActivateOutdoorFog(ClassicFramebuffer? fb, bool clearHorizonToFog, int horizonY)
    {
        LevelDayCycleHelper.BeginActiveFog(ref state.FogFlags, session.State.Carryover.Render);
        ResetLightRowLimitsAndSync();
        tables.SetupFogLightTable(fb);

        if (clearHorizonToFog && fb != null)
            LevelLightMath.FillRect(fb, 0, 0, ClassicFramebuffer.Width, horizonY, state.FogFlags.FogFillColor);

        state.Range.PlayerLightRadius = LevelLightConstants.FogPlayerLightRadius;
        state.Lists.NearLightCount = 1;
        sources.SyncPlayerLightSlot();
        SetFullDaylight(false);
        return true;
    }

    private bool ClearOutdoorFog(ClassicFramebuffer? fb)
    {
        var hasStepped = motor.Physics.HasFlag(PlayerPhysicsFlags.HasSteppedPhysics);

        if (LevelDayCycleHelper.ResolveClearFogTransition(
                ref state.FogFlags, session.State.Carryover.Render, IsOutdoor, hasStepped, state.IsFogActive))
            tables.ResetLightTableClear(fb);

        return false;
    }

    private bool IsStartDungeonColdBoot() =>
        grid.Meta.AreaKind == ArenaAreaKind.StartDungeon
        && session.Geography.Location.ActiveMifName.Equals(WorldGeography.StartDungeonMif, StringComparison.OrdinalIgnoreCase)
        && !motor.Physics.HasFlag(PlayerPhysicsFlags.HasSteppedPhysics);

    private void ApplyStartDungeonColdStartState()
    {
        LevelDayCycleHelper.ApplyStartDungeonColdStart(ref state.Camera, ref state.Range);
        sources.SyncPlayerLightSlot();
    }

    private void ApplyNightLight(ClassicFramebuffer? fb)
    {
        ref var day = ref state.DayCycle;
        SetFullDaylight(false);
        ResetLightRowLimitsAndSync();
        NightSwitch(fb);

        if (LevelDayCycleHelper.IsSameSkyLightLevel(
                ref day, LevelLightConstants.NightSkyLightLevel, session.State.Carryover.Render))
            return;

        day.SkyLightLevel = LevelLightConstants.NightSkyLightLevel;
        LevelDayCycleHelper.UpdateWaterRelightCarryover(
            session.State.Carryover.Render, LevelLightConstants.NightSkyLightLevel >> 8);
        day.NeedsSkyObjectRebuild = true;
        day.NeedsWaterRelight = true;
        tables.ApplyLampColorToPalette(LevelLightConstants.NightLampColor, fb);
    }

    private void ApplyTwilightLight(int skyTime, ClassicFramebuffer? fb)
    {
        ref var day = ref state.DayCycle;
        var isDusk = skyTime > LevelLightConstants.DayEndTime;
        SetFullDaylight(false);
        NightSwitch(fb);
        var stepIndex = Math.Clamp(
            isDusk ? LevelLightConstants.SunsetEndTime - skyTime : skyTime - LevelLightConstants.SunriseStartTime, 0, 15);
        var level = state.Tables.TwilightLightLevels[stepIndex];

        if (LevelDayCycleHelper.IsSameSkyLightLevel(ref day, level, session.State.Carryover.Render))
            return;

        day.SkyLightLevel = level;
        LevelDayCycleHelper.UpdateWaterRelightCarryover(session.State.Carryover.Render, level >> 8);
        tables.ApplyLampColorToPalette(state.Tables.TwilightLampColors[stepIndex], fb);
        day.NeedsSkyObjectRebuild = true;
        day.NeedsWaterRelight = true;
        LevelDayCycleHelper.ApplyTwilightRowLimits(ref state.Range, level);
        SyncLightRowLimitsToCarryover();
    }

    private void ResetLightRowLimitsAndSync()
    {
        evaluator.ResetLightRowLimits();
        SyncLightRowLimitsToCarryover();
    }

    private void SyncLightRowLimitsToCarryover()
    {
        ref readonly var range = ref state.Range;
        session.State.Carryover.Render.SetCarriedLightRowLimits(range.LightRowLimit, range.LightRowDark, range.LightRowFar);
    }

    private void ApplyFullDaylight(ClassicFramebuffer? fb)
    {
        ref var day = ref state.DayCycle;
        day.SkyLightLevel = LevelLightConstants.FullDayLightLevel;

        if (day.IsDaySwitchActive && (session.State.Flags.GameFlags & GameFlagDayActive) != 0)
            return;

        day.IsDaySwitchActive = true;
        DaySwitch();
        LevelDayCycleHelper.UpdateWaterRelightCarryover(session.State.Carryover.Render, 0);
        day.NeedsWaterRelight = true;
        day.SkyLightLevel = LevelLightConstants.FullDayLightLevel;

        if (state.FogFlags.OutdoorFogFlags != 0 || session.Geography.Weather.IsOutdoorFog)
        {
            tables.ApplyLampColorToPalette(LevelLightConstants.FogLampColor, fb);
            return;
        }

        SetFullDaylight(true);
        tables.ApplyLampColorToPalette(LevelLightConstants.DayLampColor, fb);
    }

    private void SetFullDaylight(bool enabled)
    {
        state.DayCycle.IsFullDaylight = enabled;
        var flags = session.State.Save.Meta.SavedMapFlags;
        session.State.Save.Meta.SavedMapFlags = enabled
            ? (ushort)(flags | MapFlagFullDaylight)
            : (ushort)(flags & ~MapFlagFullDaylight);
    }
}
