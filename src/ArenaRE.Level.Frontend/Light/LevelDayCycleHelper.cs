namespace ArenaRE;

/// <summary>Pure day/night cycle, fog flag, twilight limit, sky window, and fog-preview state transition helpers.</summary>
public static class LevelDayCycleHelper
{
    /// <summary>Resets per-level day cycle, camera cold-start, range, sky asset, and fog scroll fields.</summary>
    public static void ResetStateForLevel(
        ref LevelLightDayCycleState day,
        ref LevelLightCameraState camera,
        ref LevelLightRangeState range,
        ref LevelLightSkyAssetsData skyAssets,
        ref LevelLightFogFlagsState fogFlags,
        WorldRenderCarryover renderCarry)
    {
        day.IsDaySwitchActive = false;
        day.IsNightSwitchActive = false;
        day.IsFullDaylight = false;
        day.SkyLightLevel = LevelLightConstants.FullDayLightLevel;
        day.SkyPaletteWindow = LevelLightState.InvalidKey;
        day.DitherStateTag = LevelLightState.InvalidKey;
        camera.StartDungeonColdStartActive = false;
        range.NearLightCoarseKey = LevelLightState.InvalidKey;
        skyAssets.SkyColorsLoaded = false;
        fogFlags.FogScrollX = renderCarry.FogScrollX;
        fogFlags.FogScrollY = renderCarry.FogScrollY;
        fogFlags.SuppressSkyGradientForStaleFog = false;
        fogFlags.PreserveDrawPageForStaleFog = false;
    }

    /// <summary>Computes initial level and outdoor fog flag bytes and returns whether outdoor fog is active.</summary>
    public static bool ConfigureInitialFogFlags(
        ref LevelLightFogFlagsState fogFlags,
        WorldRenderCarryover renderCarry,
        bool hasCeilingInf,
        bool gridHasFog,
        bool isLoadedFromSave,
        bool isOutdoor,
        bool isOutdoorFog,
        int skyDay)
    {
        if (hasCeilingInf)
            renderCarry.CarriedLevelFogFlags = gridHasFog ? (byte)0x01 : (byte)0x00;

        if (isLoadedFromSave)
            renderCarry.CarriedLevelFogFlags = (byte)(renderCarry.CarriedLevelFogFlags & ~LevelLightState.FogBuiltBit);

        fogFlags.LevelFogFlags = gridHasFog ? (byte)0x01 : renderCarry.CarriedLevelFogFlags;
        var hasOutdoorFog = isOutdoor && isOutdoorFog;
        var hasFogOverlay = hasOutdoorFog && (skyDay & 0x08) != 0;
        fogFlags.OutdoorFogFlags = hasOutdoorFog
            ? (byte)(LevelLightState.OutdoorFogPresentBit | (hasFogOverlay ? LevelLightState.OutdoorFogActiveBit : 0))
            : (byte)0x00;
        return hasOutdoorFog;
    }

    /// <summary>Updates outdoor fog presence and overlay bits when indoor level fog flags are clear.</summary>
    public static void UpdateOutdoorFogFlags(ref LevelLightFogFlagsState fogFlags, bool wantOutdoorFog, bool wantOverlay)
    {
        if (fogFlags.LevelFogFlags != 0)
            return;

        if (wantOutdoorFog)
            fogFlags.OutdoorFogFlags |= LevelLightState.OutdoorFogPresentBit;
        else fogFlags.OutdoorFogFlags = (byte)(fogFlags.OutdoorFogFlags & ~LevelLightState.OutdoorFogPresentBit);

        if (wantOverlay)
            fogFlags.OutdoorFogFlags |= LevelLightState.OutdoorFogActiveBit;
        else fogFlags.OutdoorFogFlags = (byte)(fogFlags.OutdoorFogFlags & ~LevelLightState.OutdoorFogActiveBit);
    }

    /// <summary>Captures fog, light-table, and daylight state into a <see cref="FogPreviewSnapshot"/>.</summary>
    public static FogPreviewSnapshot CaptureFogPreview(
        in LevelLightFogFlagsState fogFlags,
        in LevelLightRangeState range,
        in LevelLightDayCycleState day,
        LightTable? activeLightTable,
        VgaRgb6 activeLampColor,
        int nearLightCount,
        ushort savedMapFlags,
        WorldRenderCarryover renderCarry,
        WorldWeatherState weather)
    {
        var packed = (uint)renderCarry.CarriedLevelFogFlags
            | (renderCarry.StaleFogActiveFromPreviousArea ? 0x100u : 0u)
            | (weather.IsOutdoorFog ? 0x200u : 0u)
            | (renderCarry.CarriedFogLightRadius ? 0x400u : 0u)
            | ((uint)weather.OutdoorFogWantedFlags << 12);
        return new(fogFlags, range, day, activeLightTable, activeLampColor, nearLightCount, savedMapFlags, packed);
    }

    /// <summary>Restores fog, light-table, and daylight state from a <see cref="FogPreviewSnapshot"/>.</summary>
    public static void RestoreFogPreview(
        in FogPreviewSnapshot snapshot,
        ref LevelLightFogFlagsState fogFlags,
        ref LevelLightRangeState range,
        ref LevelLightDayCycleState day,
        ref LightTable? activeLightTable,
        ref VgaRgb6 activeLampColor,
        ref int nearLightCount,
        out ushort savedMapFlags,
        WorldRenderCarryover renderCarry,
        WorldWeatherState weather)
    {
        fogFlags = snapshot.FogFlags;
        range = snapshot.Range;
        day = snapshot.DayCycle;
        activeLightTable = snapshot.ActiveLightTable;
        activeLampColor = snapshot.ActiveLampColor;
        nearLightCount = snapshot.NearLightCount;
        savedMapFlags = snapshot.SavedMapFlags;
        renderCarry.CarriedLevelFogFlags = (byte)(snapshot.PackedCarryFlags & 0xFFu);
        renderCarry.StaleFogActiveFromPreviousArea = (snapshot.PackedCarryFlags & 0x100u) != 0;
        weather.IsOutdoorFog = (snapshot.PackedCarryFlags & 0x200u) != 0;
        renderCarry.CarriedFogLightRadius = (snapshot.PackedCarryFlags & 0x400u) != 0;
        weather.OutdoorFogWantedFlags = (byte)((snapshot.PackedCarryFlags >> 12) & 0xFFu);
    }

    /// <summary>Updates the sliding 8-entry outdoor sky palette window and detects half-day dither transitions.</summary>
    public static SkyStepResult StepSkyWindowAndDither(
        int skyTime,
        ref LevelLightDayCycleState day,
        ref LevelLightSkyAssetsData skyAssets,
        ClassicFramebuffer? fb)
    {
        var windowOffset = 0;

        if (skyTime > LevelLightConstants.SunriseStartTime && skyTime < LevelLightConstants.SunsetEndTime)
            windowOffset = ((skyTime - LevelLightConstants.SunriseStartTime) >> 1) * 3;

        var paletteUpdated = false;

        if (day.SkyPaletteWindow != windowOffset)
        {
            day.SkyPaletteWindow = windowOffset;
            paletteUpdated = true;
            var rgbLen = LevelLightConstants.SkyPaletteEntryCount * 3;

            if (fb != null && windowOffset + rgbLen <= skyAssets.SkyColorsRgb6.Length)
            {
                LevelLightMath.WriteVgaPalette(
                    fb,
                    LevelLightConstants.SkyPaletteStartIndex,
                    LevelLightConstants.SkyPaletteEntryCount,
                    skyAssets.SkyColorsRgb6.AsSpan(windowOffset, rgbLen));
            }
        }

        var afternoon = skyTime >= LevelLightConstants.NoonTime;
        var targetTag = afternoon ? 1 : 0;
        var ditherChanged = false;

        if (day.DitherStateTag != targetTag)
        {
            day.DitherStateTag = targetTag;
            skyAssets.IsAfternoonDither = afternoon;
            ditherChanged = true;
        }

        return new(paletteUpdated, windowOffset, skyAssets.IsAfternoonDither, ditherChanged);
    }

    /// <summary>Applies cold-start lighting range limits for the Imperial Prison Start Dungeon.</summary>
    public static void ApplyStartDungeonColdStart(ref LevelLightCameraState camera, ref LevelLightRangeState range)
    {
        camera.StartDungeonColdStartActive = true;
        range.LightRowLimit = LevelLightConstants.ColdStartLightRowLimit;
        range.LightRowDark = LevelLightConstants.ColdStartLightRowDark;
        range.LightRowFar = LevelLightConstants.DefaultLightRowFar;
        range.PlayerLightRadius = LevelLightConstants.ColdStartPlayerLightRadius;
    }

    /// <summary>Computes twilight light row limits from an 8.8 sky light level.</summary>
    public static void ApplyTwilightRowLimits(ref LevelLightRangeState range, int lightLevel)
    {
        var row = lightLevel >> 8;
        var halfMinusOne = Math.Max(0, (row >> 1) - 1);
        range.LightRowLimit = halfMinusOne + row;
        range.LightRowDark = Math.Max(0, range.LightRowLimit - 1);
        range.LightRowFar = range.LightRowDark + 2;
    }

    /// <summary>Records the active water shade row in carryover state and invalidates the frame-0 water overlay.</summary>
    public static void UpdateWaterRelightCarryover(WorldRenderCarryover renderCarry, int shadeRow)
    {
        renderCarry.CachedWaterShadeRow = shadeRow;
        renderCarry.WaterBackdropCached = true;
        renderCarry.WaterFrame0OverflowOverlay = null;
    }

    /// <summary>
    /// Checks whether <paramref name="targetLevel"/> matches the current sky light level and refreshes stale water cache.
    /// </summary>
    public static bool IsSameSkyLightLevel(
        ref LevelLightDayCycleState day, int targetLevel, WorldRenderCarryover renderCarry)
    {
        if (day.SkyLightLevel != targetLevel)
            return false;

        if (!renderCarry.WaterBackdropCached)
        {
            UpdateWaterRelightCarryover(renderCarry, targetLevel >> 8);
            day.NeedsWaterRelight = true;
        }

        return true;
    }

    /// <summary>Applies active fog flags and carryover markers before rebuilding the fog light table.</summary>
    public static void BeginActiveFog(ref LevelLightFogFlagsState fogFlags, WorldRenderCarryover renderCarry)
    {
        fogFlags.SuppressSkyGradientForStaleFog = false;
        fogFlags.PreserveDrawPageForStaleFog = false;
        renderCarry.StaleFogActiveFromPreviousArea = true;
        renderCarry.CarriedFogLightRadius = true;
    }

    /// <summary>Updates stale-fog carryover flags when fog is inactive and returns whether to reset the light table clear.</summary>
    public static bool ResolveClearFogTransition(
        ref LevelLightFogFlagsState fogFlags,
        WorldRenderCarryover renderCarry,
        bool isOutdoor,
        bool hasStepped,
        bool isFogActive)
    {
        if (renderCarry.StaleFogActiveFromPreviousArea && (!hasStepped || isFogActive))
        {
            fogFlags.SuppressSkyGradientForStaleFog = isOutdoor;
            fogFlags.PreserveDrawPageForStaleFog = isOutdoor && hasStepped;

            if (!hasStepped)
                return false;

            renderCarry.StaleFogActiveFromPreviousArea = false;
            return true;
        }

        fogFlags.SuppressSkyGradientForStaleFog = false;
        fogFlags.PreserveDrawPageForStaleFog = false;
        renderCarry.StaleFogActiveFromPreviousArea = false;
        return isFogActive;
    }

    /// <summary>Copies carried light row limits from world render carryover into <paramref name="range"/>.</summary>
    public static void RestoreCarriedLightRowLimits(ref LevelLightRangeState range, WorldRenderCarryover renderCarry)
    {
        var (limit, dark, far) = renderCarry.CarriedLightRowLimits;
        range.LightRowLimit = limit;
        range.LightRowDark = dark;
        range.LightRowFar = far;
    }
}
