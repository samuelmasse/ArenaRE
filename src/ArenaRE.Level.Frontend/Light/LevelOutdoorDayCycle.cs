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
    public void InitializeForLevel(ClassicFramebuffer? fb, InfDescriptor? flatLightInfOverride)
    {
        tables.EnsureTablesInitialized();
        sources.ClearDynamicLights();
        RestoreCarriedLightRowLimits();

        ref var day = ref state.DayCycle;
        day.IsDaySwitchActive = false;
        day.IsNightSwitchActive = false;
        day.IsFullDaylight = false;
        day.SkyLightLevel = LevelLightConstants.FullDayLightLevel;
        day.SkyPaletteWindow = LevelLightState.InvalidKey;
        day.DitherStateTag = LevelLightState.InvalidKey;
        state.Camera.StartDungeonColdStartActive = false;
        state.Range.NearLightCoarseKey = LevelLightState.InvalidKey;
        state.SkyAssets.SkyColorsLoaded = false;
        ref var fogFlags = ref state.FogFlags;
        var renderCarry = session.State.Carryover.Render;
        fogFlags.FogScrollX = renderCarry.FogScrollX;
        fogFlags.FogScrollY = renderCarry.FogScrollY;
        fogFlags.SuppressSkyGradientForStaleFog = false;
        fogFlags.PreserveDrawPageForStaleFog = false;

        if (grid.Meta.Inf is { Metadata.CeilingTextureId: >= 0 })
            renderCarry.CarriedLevelFogFlags = grid.Meta.HasFog ? (byte)0x01 : (byte)0x00;

        if (grid.Meta.IsLoadedFromSave)
            renderCarry.CarriedLevelFogFlags = (byte)(renderCarry.CarriedLevelFogFlags & ~LevelLightState.FogBuiltBit);

        fogFlags.LevelFogFlags = grid.Meta.HasFog ? (byte)0x01 : renderCarry.CarriedLevelFogFlags;
        session.Clock.FixedSkyNoon = fogFlags.LevelFogFlags != 0;
        var hasOutdoorFog = IsOutdoor && session.Geography.Weather.IsOutdoorFog;
        var hasFogOverlay = hasOutdoorFog && (session.Clock.SkyDay & 0x08) != 0;
        fogFlags.OutdoorFogFlags = hasOutdoorFog
            ? (byte)(LevelLightState.OutdoorFogPresentBit | (hasFogOverlay ? LevelLightState.OutdoorFogActiveBit : 0))
            : (byte)0x00;

        if (hasOutdoorFog)
            tables.RestoreLightTable(LevelLightConstants.FogFillColorValue, true);
        else tables.ResetLightTableClear(fb, true);

        if (grid.Meta.IsLoadedFromSave)
            sources.LoadStaticLightsOnly();
        else sources.RebuildFlatLights(flatLightInfOverride);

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
        {
            NightSwitch(fb);
        }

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

    /// <summary>Captures fog, light-table, and daylight transition state before an initial world preview render.</summary>
    public FogPreviewSnapshot CaptureFogPreviewState()
    {
        var renderCarry = session.State.Carryover.Render;
        var packed = (uint)renderCarry.CarriedLevelFogFlags
            | (renderCarry.StaleFogActiveFromPreviousArea ? 0x100u : 0u)
            | (session.Geography.Weather.IsOutdoorFog ? 0x200u : 0u)
            | (renderCarry.CarriedFogLightRadius ? 0x400u : 0u)
            | ((uint)session.Geography.Weather.OutdoorFogWantedFlags << 12);
        return new(
            state.FogFlags,
            state.Range,
            state.DayCycle,
            state.Tables.ActiveLightTable,
            state.SkyAssets.ActiveLampColor,
            state.Lists.NearLightCount,
            session.State.Save.Meta.SavedMapFlags,
            packed);
    }

    /// <summary>Restores fog, light-table, and daylight transition state captured before an initial world preview render.</summary>
    public void RestoreFogPreviewState(in FogPreviewSnapshot snapshot)
    {
        state.FogFlags = snapshot.FogFlags;
        state.Range = snapshot.Range;
        state.DayCycle = snapshot.DayCycle;
        state.Tables.ActiveLightTable = snapshot.ActiveLightTable;
        state.SkyAssets.ActiveLampColor = snapshot.ActiveLampColor;
        state.Lists.NearLightCount = snapshot.NearLightCount;
        session.State.Save.Meta.SavedMapFlags = snapshot.SavedMapFlags;
        var renderCarry = session.State.Carryover.Render;
        renderCarry.CarriedLevelFogFlags = (byte)(snapshot.PackedCarryFlags & 0xFFu);
        renderCarry.StaleFogActiveFromPreviousArea = (snapshot.PackedCarryFlags & 0x100u) != 0;
        session.Geography.Weather.IsOutdoorFog = (snapshot.PackedCarryFlags & 0x200u) != 0;
        renderCarry.CarriedFogLightRadius = (snapshot.PackedCarryFlags & 0x400u) != 0;
        session.Geography.Weather.OutdoorFogWantedFlags = (byte)((snapshot.PackedCarryFlags >> 12) & 0xFFu);
        sources.SyncPlayerLightSlot();
    }

    /// <summary>Updates the sliding 8-entry outdoor sky palette window and half-day sky dither pattern.</summary>
    public SkyStepResult UpdateSkyStep(ClassicFramebuffer? fb)
    {
        tables.EnsureTablesInitialized();
        tables.EnsureSkyColorsLoaded();
        var skyTime = session.Clock.SkyTime & 0x3FF;
        var windowOffset = 0;

        if (skyTime > LevelLightConstants.SunriseStartTime && skyTime < LevelLightConstants.SunsetEndTime)
            windowOffset = ((skyTime - LevelLightConstants.SunriseStartTime) >> 1) * 3;

        var paletteUpdated = false;
        ref var day = ref state.DayCycle;

        if (day.SkyPaletteWindow != windowOffset)
        {
            day.SkyPaletteWindow = windowOffset;
            paletteUpdated = true;
            var rgbLen = LevelLightConstants.SkyPaletteEntryCount * 3;

            if (fb != null && windowOffset + rgbLen <= state.SkyAssets.SkyColorsRgb6.Length)
            {
                LevelLightMath.WriteVgaPalette(
                    fb,
                    LevelLightConstants.SkyPaletteStartIndex,
                    LevelLightConstants.SkyPaletteEntryCount,
                    state.SkyAssets.SkyColorsRgb6.AsSpan(windowOffset, rgbLen));
            }
        }

        var afternoon = skyTime >= LevelLightConstants.NoonTime;
        var targetTag = afternoon ? 1 : 0;
        var ditherChanged = false;

        if (day.DitherStateTag != targetTag)
        {
            day.DitherStateTag = targetTag;
            state.SkyAssets.IsAfternoonDither = afternoon;
            ditherChanged = true;
            tables.LoadSkyDitherPattern(afternoon);
        }

        return new(paletteUpdated, windowOffset, state.SkyAssets.IsAfternoonDither, ditherChanged);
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
        if (state.DayCycle.IsNightSwitchActive
            && (session.State.Flags.GameFlags & GameFlagNightActive) != 0)
            return;

        tables.ResetLightTableClear(fb);
        state.DayCycle.IsNightSwitchActive = true;
        state.DayCycle.IsDaySwitchActive = false;
        session.State.Flags.GameFlags = (ushort)((session.State.Flags.GameFlags | GameFlagNightActive) & ~GameFlagDayActive);
        sources.RebuildFlatLights(null);

        if (!IsWilderness)
            LevelStreetLampSwitcher.IgniteCityStreetLamps(grid, ref state.Lists);

        state.Range.NearLightCoarseKey = LevelLightState.InvalidKey;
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
        ref var fogFlags = ref state.FogFlags;

        if (fogFlags.LevelFogFlags == 0)
        {
            if (wantOutdoorFog)
                fogFlags.OutdoorFogFlags |= LevelLightState.OutdoorFogPresentBit;
            else fogFlags.OutdoorFogFlags = (byte)(fogFlags.OutdoorFogFlags & ~LevelLightState.OutdoorFogPresentBit);

            if (wantOverlay)
                fogFlags.OutdoorFogFlags |= LevelLightState.OutdoorFogActiveBit;
            else fogFlags.OutdoorFogFlags = (byte)(fogFlags.OutdoorFogFlags & ~LevelLightState.OutdoorFogActiveBit);
        }

        var activeFog = fogFlags.LevelFogFlags != 0 || wantOutdoorFog;
        var renderCarry = session.State.Carryover.Render;

        if (activeFog)
        {
            fogFlags.SuppressSkyGradientForStaleFog = false;
            fogFlags.PreserveDrawPageForStaleFog = false;
            renderCarry.StaleFogActiveFromPreviousArea = true;
            renderCarry.CarriedFogLightRadius = true;
            ResetLightRowLimitsAndSync();
            tables.SetupFogLightTable(fb);

            if (clearHorizonToFog && fb != null)
                LevelLightMath.FillRect(fb, 0, 0, ClassicFramebuffer.Width, horizonY, fogFlags.FogFillColor);

            state.Range.PlayerLightRadius = LevelLightConstants.FogPlayerLightRadius;
            state.Lists.NearLightCount = 1;
            sources.SyncPlayerLightSlot();
            SetFullDaylight(false);
            return true;
        }

        if (renderCarry.StaleFogActiveFromPreviousArea)
        {
            var hasStepped = motor.Physics.HasFlag(PlayerPhysicsFlags.HasSteppedPhysics);
            fogFlags.SuppressSkyGradientForStaleFog = IsOutdoor;
            fogFlags.PreserveDrawPageForStaleFog = IsOutdoor && hasStepped;

            if (hasStepped)
            {
                renderCarry.StaleFogActiveFromPreviousArea = false;

                if (state.IsFogActive)
                    tables.ResetLightTableClear(fb);
            }

            return false;
        }

        fogFlags.SuppressSkyGradientForStaleFog = false;
        fogFlags.PreserveDrawPageForStaleFog = false;
        renderCarry.StaleFogActiveFromPreviousArea = false;

        if (state.IsFogActive)
            tables.ResetLightTableClear(fb);

        return false;
    }

    /// <summary>Computes deterministic distant mountain and cloud counts from location seed and climate.</summary>
    public (int MountainCount, int CloudCount, string MountainVariantPrefix) ComputeSkyObjectLayout() =>
        LevelStreetLampSwitcher.ComputeSkyObjectLayout(session);

    private bool IsStartDungeonColdBoot() =>
        grid.Meta.AreaKind == ArenaAreaKind.StartDungeon
        && session.Geography.Location.ActiveMifName.Equals(WorldGeography.StartDungeonMif, StringComparison.OrdinalIgnoreCase)
        && !motor.Physics.HasFlag(PlayerPhysicsFlags.HasSteppedPhysics);

    private void ApplyStartDungeonColdStartState()
    {
        state.Camera.StartDungeonColdStartActive = true;
        ref var range = ref state.Range;
        range.LightRowLimit = LevelLightConstants.ColdStartLightRowLimit;
        range.LightRowDark = LevelLightConstants.ColdStartLightRowDark;
        range.LightRowFar = LevelLightConstants.DefaultLightRowFar;
        range.PlayerLightRadius = LevelLightConstants.ColdStartPlayerLightRadius;
        sources.SyncPlayerLightSlot();
    }

    private void ApplyNightLight(ClassicFramebuffer? fb)
    {
        ref var day = ref state.DayCycle;
        SetFullDaylight(false);
        ResetLightRowLimitsAndSync();
        NightSwitch(fb);

        if (day.SkyLightLevel == LevelLightConstants.NightSkyLightLevel)
        {
            if (!session.State.Carryover.Render.WaterBackdropCached)
            {
                UpdateWaterRelightCarryover(LevelLightConstants.NightSkyLightLevel >> 8);
                day.NeedsWaterRelight = true;
            }

            return;
        }

        day.SkyLightLevel = LevelLightConstants.NightSkyLightLevel;
        UpdateWaterRelightCarryover(LevelLightConstants.NightSkyLightLevel >> 8);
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
            isDusk ? LevelLightConstants.SunsetEndTime - skyTime : skyTime - LevelLightConstants.SunriseStartTime,
            0,
            15);
        var level = state.Tables.TwilightLightLevels[stepIndex];

        if (level == day.SkyLightLevel)
        {
            if (!session.State.Carryover.Render.WaterBackdropCached)
            {
                UpdateWaterRelightCarryover(level >> 8);
                day.NeedsWaterRelight = true;
            }

            return;
        }

        day.SkyLightLevel = level;
        UpdateWaterRelightCarryover(level >> 8);
        tables.ApplyLampColorToPalette(state.Tables.TwilightLampColors[stepIndex], fb);
        day.NeedsSkyObjectRebuild = true;
        day.NeedsWaterRelight = true;
        var row = level >> 8;
        var halfMinusOne = Math.Max(0, (row >> 1) - 1);
        ref var range = ref state.Range;
        range.LightRowLimit = halfMinusOne + row;
        range.LightRowDark = Math.Max(0, range.LightRowLimit - 1);
        range.LightRowFar = range.LightRowDark + 2;
        SyncLightRowLimitsToCarryover();
    }

    private void ResetLightRowLimitsAndSync()
    {
        evaluator.ResetLightRowLimits();
        SyncLightRowLimitsToCarryover();
    }

    private void RestoreCarriedLightRowLimits()
    {
        var (limit, dark, far) = session.State.Carryover.Render.CarriedLightRowLimits;
        ref var range = ref state.Range;
        range.LightRowLimit = limit;
        range.LightRowDark = dark;
        range.LightRowFar = far;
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
        UpdateWaterRelightCarryover(0);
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

    private void UpdateWaterRelightCarryover(int shadeRow)
    {
        var renderCarry = session.State.Carryover.Render;
        renderCarry.CachedWaterShadeRow = shadeRow;
        renderCarry.WaterBackdropCached = true;
        renderCarry.WaterFrame0OverflowOverlay = null;
    }
}
