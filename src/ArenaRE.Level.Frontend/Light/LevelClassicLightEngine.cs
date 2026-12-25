namespace ArenaRE;

/// <summary>
/// Level-scoped classic lighting, 24-hour outdoor daylight/twilight cycle, street-lamp toggling,
/// dynamic point lights, behind-wall occlusion, 9-point tile/row lighting, and outdoor 8x8 fog facade.
/// </summary>
[Level]
public class LevelClassicLightEngine(
    LevelVoxelGrid grid,
    LevelLightState state,
    LevelLightTableLoader tables,
    LevelLightSourcePool sources,
    LevelLightEvaluator evaluator,
    LevelOutdoorDayCycle dayCycle,
    LevelFogOverlayRenderer fog)
{
    /// <summary>Gets the active expanded 15-row light table.</summary>
    public LightTable ActiveLightTable => tables.ActiveLightTable;
    /// <summary>Gets the clear-weather 15-row <c>NORMAL.LGT</c> table.</summary>
    public LightTable NormalLightTable => tables.NormalLightTable;
    /// <summary>Gets the fog 15-row <c>FOG.LGT</c> table.</summary>
    public LightTable FogLightTable => tables.FogLightTable;
    /// <summary>Gets whether the active level is outdoors.</summary>
    public bool IsOutdoor => grid.Meta.IsOutdoorSky || grid.Meta.AreaKind is ArenaAreaKind.City or ArenaAreaKind.Wilderness;
    /// <summary>Gets whether the active level is wilderness.</summary>
    public bool IsWilderness => grid.Meta.AreaKind == ArenaAreaKind.Wilderness;
    /// <summary>Gets whether full unshaded daylight is currently active.</summary>
    public bool IsFullDaylight => state.DayCycle.IsFullDaylight;
    /// <summary>Gets whether fog shading is currently active.</summary>
    public bool IsFogActive => state.IsFogActive;
    /// <summary>Gets whether the outdoor 8x8 fog screen overlay is active.</summary>
    public bool IsFogOverlayActive => state.IsFogOverlayActive;
    /// <summary>Gets or sets whether the outdoor 8x8 fog overlay has been applied to the current draw page.</summary>
    public bool IsFogOverlayAppliedOnDrawPage
    {
        get => state.FogFlags.IsFogOverlayApplied;
        set => state.FogFlags.IsFogOverlayApplied = value;
    }
    /// <summary>Gets the last captured 40x25 outdoor fog overlay grid quantized to 4.4 shade-row precision.</summary>
    public ReadOnlySpan<byte> LastFogGridQuantized => fog.LastFogGridQuantized;
    /// <summary>Gets whether a previous foggy area suppresses the outdoor sky gradient on frame 0.</summary>
    public bool SuppressSkyGradientForStaleFog => state.FogFlags.SuppressSkyGradientForStaleFog;
    /// <summary>Gets whether a mid-level fog exit preserves the prior draw-page sky pixels for one frame.</summary>
    public bool PreserveDrawPageForStaleFog => state.FogFlags.PreserveDrawPageForStaleFog;
    /// <summary>Gets the active dark or fog fill palette index.</summary>
    public byte FogFillColor => state.FogFlags.FogFillColor;
    /// <summary>Gets the active behind-wall occlusion penalty.</summary>
    public int BehindWallPenalty =>
        IsOutdoor ? LevelLightConstants.OutdoorBehindWallPenalty : LevelLightConstants.IndoorBehindWallPenalty;
    /// <summary>Gets the active shade row visibility cutoff.</summary>
    public int LightRowLimit => state.Range.LightRowLimit;
    /// <summary>Gets the active darkest textured shade row.</summary>
    public int LightRowDark => state.Range.LightRowDark;
    /// <summary>Gets the active beyond-radius far shade row.</summary>
    public int LightRowFar => state.Range.LightRowFar;
    /// <summary>Gets the active player personal light radius in world units.</summary>
    public int PlayerLightRadius => state.Range.PlayerLightRadius;
    /// <summary>Gets the current outdoor sky light level.</summary>
    public int SkyLightLevel => state.DayCycle.SkyLightLevel;
    /// <summary>Gets the active 8.8 ambient shade level.</summary>
    public int AmbientLightLevel88 => state.DayCycle.IsFullDaylight
        ? 0
        : IsOutdoor
            ? (state.DayCycle.SkyLightLevel == LevelLightConstants.FullDayLightLevel ? 0 : state.DayCycle.SkyLightLevel)
            : state.Range.LightRowDark << 8;
    /// <summary>Gets the latest VGA DAC <c>0x71</c> lamp or fog glow color.</summary>
    public VgaRgb6 ActiveLampColor => state.SkyAssets.ActiveLampColor;
    /// <summary>Gets whether the afternoon sky dither table is loaded.</summary>
    public bool IsAfternoonDither => state.SkyAssets.IsAfternoonDither;
    /// <summary>Gets the active 8x100 sky dither pattern bytes.</summary>
    public ReadOnlySpan<byte> ActiveSkyDitherPattern => state.SkyAssets.SkyDitherPattern;
    /// <summary>Gets the active 768-byte 6-bit outdoor sky gradient palette.</summary>
    public ReadOnlySpan<byte> SkyColorsRgb6 => state.SkyAssets.SkyColorsRgb6;
    /// <summary>Gets whether distant sky objects should be rebuilt by the sky renderer.</summary>
    public bool NeedsSkyObjectRebuild => state.DayCycle.NeedsSkyObjectRebuild;
    /// <summary>Gets whether water textures should be relit at the current sky light level.</summary>
    public bool NeedsWaterRelight => state.DayCycle.NeedsWaterRelight;
    /// <summary>Gets the active static level light list.</summary>
    public ReadOnlySpan<PointLightSource> LevelLights => state.Lists.LevelLights.AsSpan(0, state.Lists.LevelLightCount);
    /// <summary>Gets the active near light list including slot 0 player light.</summary>
    public ReadOnlySpan<PointLightSource> NearLights => state.Lists.NearLights.AsSpan(0, state.Lists.NearLightCount);
    /// <summary>Gets the packed active dynamic moving light list.</summary>
    public ReadOnlySpan<PointLightSource> DynamicLights =>
        state.Lists.PackedMovingLights.AsSpan(0, state.Lists.PackedMovingLightCount);
    /// <summary>Gets the last computed 40x25 fog grid values in 8.8 fixed point.</summary>
    public ReadOnlySpan<ushort> FogGrid =>
        state.Fog.Grid.AsSpan(0, LevelLightConstants.FogGridRows * LevelLightConstants.FogGridColumns);

    /// <summary>Gets the 128x128 8.8 fixed-point outdoor fog noise map, loading it on first access.</summary>
    public ReadOnlySpan<ushort> GetFogNoiseMap()
    {
        tables.EnsureFogNoiseLoaded();
        return state.Fog.NoiseMap;
    }

    /// <summary>Gets or sets the outdoor fog flags byte.</summary>
    public byte OutdoorFogFlags
    {
        get => state.FogFlags.OutdoorFogFlags;
        set => state.FogFlags.OutdoorFogFlags = value;
    }

    /// <summary>Gets or sets the level fog flags byte.</summary>
    public byte LevelFogFlags
    {
        get => state.FogFlags.LevelFogFlags;
        set => state.FogFlags.LevelFogFlags = value;
    }

    /// <summary>Gets or sets optional additive torch or campfire radius bonus.</summary>
    public int CustomTorchBonusRadius
    {
        get => state.Range.CustomTorchBonusRadius;
        set => state.Range.CustomTorchBonusRadius = Math.Max(0, value);
    }

    /// <summary>Gets or sets the near-light culling reach in world units.</summary>
    public int LightReach
    {
        get => state.Range.LightReach;
        set
        {
            state.Range.LightReach = Math.Max(128, value);
            state.Range.NearLightCoarseKey = LevelLightState.InvalidKey;
        }
    }

    /// <summary>Gets or sets the current fog horizontal scroll offset.</summary>
    public ushort FogScrollX
    {
        get => state.FogFlags.FogScrollX;
        set => state.FogFlags.FogScrollX = value;
    }

    /// <summary>Gets or sets the current fog vertical scroll offset.</summary>
    public ushort FogScrollY
    {
        get => state.FogFlags.FogScrollY;
        set => state.FogFlags.FogScrollY = value;
    }

    /// <summary>Resolves an 8.8 fixed-point light level into shade rows and checkerboard dither state.</summary>
    public static void ShadeAndDither(int lightLevel, out int rowA, out int rowB, out bool dither) =>
        LevelLightMath.ShadeAndDither(lightLevel, out rowA, out rowB, out dither);

    /// <summary>Resolves an 8.8 fixed-point light level clamped to <c>0..maxRow</c>.</summary>
    public static void ShadeAndDither(int lightLevel, int maxRow, out int rowA, out int rowB, out bool dither) =>
        LevelLightMath.ShadeAndDither(lightLevel, maxRow, out rowA, out rowB, out dither);

    /// <summary>Initializes lighting for the loaded level without updating a framebuffer palette.</summary>
    public void InitializeForLevel() => dayCycle.InitializeForLevel(null, false);

    /// <summary>Initializes lighting for the loaded level and updates <paramref name="fb"/>'s palette.</summary>
    public void InitializeForLevel(ClassicFramebuffer? fb) => dayCycle.InitializeForLevel(fb, false);

    /// <summary>Initializes lighting for the loaded level, optionally using pre-scanned static lights.</summary>
    public void InitializeForLevel(ClassicFramebuffer? fb, bool usePreScannedStaticLights) =>
        dayCycle.InitializeForLevel(fb, usePreScannedStaticLights);

    /// <summary>Advances per-frame lighting state without updating a framebuffer palette.</summary>
    public void UpdateFrame() => dayCycle.UpdateFrame(null);

    /// <summary>Advances per-frame lighting state and updates <paramref name="fb"/>'s palette.</summary>
    public void UpdateFrame(ClassicFramebuffer? fb) => dayCycle.UpdateFrame(fb);

    /// <summary>Advances pre-render fog and light caches without stepping outdoor daylight/twilight.</summary>
    public void UpdatePreRenderFrame(ClassicFramebuffer? fb) => dayCycle.UpdatePreRenderFrame(fb);

    /// <summary>Clears the sky object rebuild notification flag.</summary>
    public void AcknowledgeSkyObjectRebuild() => state.DayCycle.NeedsSkyObjectRebuild = false;

    /// <summary>Clears the water relight notification flag.</summary>
    public void AcknowledgeWaterRelight() => state.DayCycle.NeedsWaterRelight = false;

    /// <summary>Resets shading row cutoff limits back to defaults.</summary>
    public void ResetLightRowLimits() => evaluator.ResetLightRowLimits();

    /// <summary>Evaluates lighting at world position <c>(worldX, worldY)</c>.</summary>
    public int EvaluateLightAt(int worldX, int worldY) => evaluator.EvaluateLightAt(worldX, worldY, -1, false);

    /// <summary>Evaluates lighting at world position <c>(worldX, worldY)</c> with explicit distance and occlusion options.</summary>
    public int EvaluateLightAt(int worldX, int worldY, int distance, bool useBehindWallFlags) =>
        evaluator.EvaluateLightAt(worldX, worldY, distance, useBehindWallFlags);

    /// <summary>Evaluates the 9-point lighting grid of map tile <c>(tileX, tileY)</c>.</summary>
    public void ComputeTileLight(int tileX, int tileY, Span<int> ninePointShadeRows88) =>
        evaluator.ComputeTileLight(tileX, tileY, ninePointShadeRows88);

    /// <summary>Sets the active 3D camera eye coordinates used for near-light slot 0 and culling.</summary>
    public void SetCameraLightPosition(int camX, int camY) => evaluator.SetCameraLightPosition(camX, camY);

    /// <summary>Computes 9 scanline light samples using wrapping row-table coordinates.</summary>
    public void ComputeRowLightsDos(
        int camX, int camY, short rawLeftU, short rawLeftV, short rawRightU, short rawRightV, Span<int> outNine88) =>
        evaluator.ComputeRowLightsDos(camX, camY, rawLeftU, rawLeftV, rawRightU, rawRightV, outNine88);

    /// <summary>Computes the left-edge scanline light sample in 8.8 fixed point.</summary>
    public int ComputeRowStartLightDos(int camX, int camY, short rawLeftU, short rawLeftV) =>
        evaluator.ComputeRowStartLightDos(camX, camY, rawLeftU, rawLeftV);

    /// <summary>Computes 9 evenly spaced horizontal light samples along a floor or ceiling span.</summary>
    public void ComputeRowLights(int startWorldX, int startWorldY, int endWorldX, int endWorldY, Span<int> ninePointShadeRows88) =>
        evaluator.ComputeRowLights(startWorldX, startWorldY, endWorldX, endWorldY, ninePointShadeRows88);

    /// <summary>Evaluates floor or ceiling point lighting across near and moving light lists.</summary>
    public int EvaluatePointLight(int pointX, int pointY) => evaluator.EvaluatePointLight(pointX, pointY);

    /// <summary>Computes wall face endpoint shade rows and delta with optional shade override.</summary>
    public FaceLightingResult ComputeFaceLighting(
        int worldX0, int worldZ0, int worldX1, int worldZ1, int faceSide, bool isDiagonal, int? tempWallShadeOverride) =>
        evaluator.ComputeFaceLighting(worldX0, worldZ0, worldX1, worldZ1, faceSide, isDiagonal, tempWallShadeOverride);

    /// <summary>Updates active player personal light radius and syncs slot 0.</summary>
    public int UpdatePlayerLightRadius() => sources.UpdatePlayerLightRadius();

    /// <summary>Copies the active static level light table as packed triples.</summary>
    public ushort[] CopyLevelLightsPacked() => sources.CopyLevelLightsPacked();

    /// <summary>Restores a previously captured static level light table.</summary>
    public void RestoreLevelLightsPacked(ReadOnlySpan<ushort> packed) => sources.RestoreLevelLightsPacked(packed);

    /// <summary>Rebuilds static level lights from level annotations and flats.</summary>
    public void RebuildFlatLights() => sources.RebuildFlatLights();

    /// <summary>Rebuilds the near-light spatial cache.</summary>
    public void RebuildNearLights(bool force) => sources.RebuildNearLights(force);

    /// <summary>Allocates a transient dynamic moving light slot.</summary>
    public int AddDynamicLight(int worldX, int worldY, int radius) => sources.AddDynamicLight(worldX, worldY, radius);

    /// <summary>Updates position and radius of an active dynamic light slot.</summary>
    public void UpdateDynamicLight(int slot, int worldX, int worldY, int radius) =>
        sources.UpdateDynamicLight(slot, worldX, worldY, radius);

    /// <summary>Frees a dynamic light slot and repacks active moving lights.</summary>
    public void RemoveDynamicLight(int slot) => sources.RemoveDynamicLight(slot);

    /// <summary>Clears all 32 dynamic transient moving light slots.</summary>
    public void ClearDynamicLights() => sources.ClearDynamicLights();

    /// <summary>Compacts all occupied dynamic light slots into <see cref="DynamicLights"/>.</summary>
    public void PackMovingLights() => sources.PackMovingLights();

    /// <summary>Restores the clear-weather shading table and clears fog-built bits.</summary>
    public void ResetLightTableClear(ClassicFramebuffer? fb) => tables.ResetLightTableClear(fb);

    /// <summary>Restores the active shading table and dark/fog fill color without modifying fog state flags.</summary>
    public void RestoreLightTable(byte fillColor, bool preserveZeroPrefix) =>
        tables.RestoreLightTable(fillColor, preserveZeroPrefix);

    /// <summary>Restores clear light-table dark rows and invalidates water caches on returning from a subscreen.</summary>
    public void RebuildLightTableAfterSubscreen() => tables.RebuildLightTableAfterSubscreen();

    /// <summary>Restores clear light-table dark rows and optionally invalidates water caches on returning from a subscreen.</summary>
    public void RebuildLightTableAfterSubscreen(bool invalidateWaterCache) =>
        tables.RebuildLightTableAfterSubscreen(invalidateWaterCache);

    /// <summary>Resets the sky palette window and uploads slots 1..8 after a rest dream vision (including indoors).</summary>
    public void ApplyDreamReturnSkyStep(ClassicFramebuffer? fb) => dayCycle.ApplyDreamReturnSkyStep(fb);

    /// <summary>Updates outdoor per-frame 24-hour lighting for the active sky clock.</summary>
    public void UpdateOutdoorLight(ClassicFramebuffer? fb) => dayCycle.UpdateOutdoorLight(fb);

    /// <summary>Captures fog and light-table transition state before an initial world preview render.</summary>
    public FogPreviewSnapshot CaptureFogPreviewState() => dayCycle.CaptureFogPreviewState();

    /// <summary>Restores fog and light-table transition state captured before an initial world preview render.</summary>
    public void RestoreFogPreviewState(in FogPreviewSnapshot snapshot) => dayCycle.RestoreFogPreviewState(in snapshot);

    /// <summary>Steps active fog state, optionally filling <c>0..horizonY</c> and clamping wall-pass lights.</summary>
    public bool StepOutdoorFog(ClassicFramebuffer? fb, bool clearHorizonToFog, int horizonY) =>
        dayCycle.StepOutdoorFog(fb, clearHorizonToFog, horizonY);

    /// <summary>Remaps pixel buffer indices through the active light table.</summary>
    public void RemapPixels(Span<byte> pixels, int lightLevel) => tables.RemapPixels(pixels, lightLevel);

    /// <summary>Runs the scrolling 8x8 outdoor fog overlay pass when active.</summary>
    public bool ApplyFogOverlay(ClassicFramebuffer fb, int clipBottom) => fog.ApplyFogOverlay(fb, clipBottom);
}
