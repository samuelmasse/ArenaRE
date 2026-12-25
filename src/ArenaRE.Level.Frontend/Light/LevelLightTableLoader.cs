namespace ArenaRE;

/// <summary>Loads and switches level light tables, sky palettes, half-day dither patterns, and fog noise.</summary>
[Level]
public class LevelLightTableLoader(
    AppArenaContent content,
    WorldSession session,
    LevelVoxelGrid grid,
    LevelPlayerMotor motor,
    LevelLightState state)
{
    private const int ImgHeaderBytes = 12;

    private byte[]? stagedInfTextureTile;
    private bool stagedInfTextureLoaded;

    private bool IsOutdoor => grid.Meta.IsOutdoorSky || grid.Meta.AreaKind is ArenaAreaKind.City or ArenaAreaKind.Wilderness;

    /// <summary>Gets the world-scoped persistent renderer carryover state.</summary>
    internal WorldRenderCarryover RenderCarryover => session.State.Carryover.Render;

    /// <summary>Gets the raw 4096-byte tile last staged into the scratch buffer during <c>.INF</c> loading.</summary>
    internal ReadOnlySpan<byte> GetLastStagedInfTextureTile()
    {
        if (!stagedInfTextureLoaded)
        {
            stagedInfTextureLoaded = true;
            var slots = grid.Meta.Inf?.TextureSlots;

            if (slots != null && slots.Count > 0 && content.IsLoaded)
            {
                var last = slots[^1];

                if (content.Archive.TryReadAllBytes(last.AssetName, out var raw)
                    && raw.Length >= TextureSet.TileBytes)
                {
                    var tileOffset = last.AssetName.EndsWith(".SET", StringComparison.OrdinalIgnoreCase)
                        ? Math.Min(last.SetFrameIndex * TextureSet.TileBytes, raw.Length - TextureSet.TileBytes)
                        : raw.Length - TextureSet.TileBytes;
                    stagedInfTextureTile = raw.AsSpan(tileOffset, TextureSet.TileBytes).ToArray();
                }
            }
        }

        return stagedInfTextureTile;
    }

    /// <summary>Gets the active expanded 15-row light table, initializing tables on first access.</summary>
    public LightTable ActiveLightTable
    {
        get
        {
            EnsureTablesInitialized();
            return state.Tables.ActiveLightTable!;
        }
    }

    /// <summary>Gets the clear-weather 15-row <c>NORMAL.LGT</c> table.</summary>
    public LightTable NormalLightTable
    {
        get
        {
            EnsureTablesInitialized();
            return state.Tables.NormalLightTable!;
        }
    }

    /// <summary>Gets the fog 15-row <c>FOG.LGT</c> table.</summary>
    public LightTable FogLightTable
    {
        get
        {
            EnsureTablesInitialized();
            return state.Tables.FogLightTable!;
        }
    }

    /// <summary>Ensures twilight tables, trig tables, and archive light tables are loaded once.</summary>
    public void EnsureTablesInitialized()
    {
        if (state.Range.TablesInitialized)
            return;

        state.Range.TablesInitialized = true;
        LoadCatalogStaticTables();
        LoadLightTablesFromArchive();
        state.Tables.ActiveLightTable = state.Tables.NormalLightTable;
        ClearDynamicSlots();
        SyncPlayerSlot();
    }

    /// <summary>Activates the fog shading table once per fog state and writes the fog lamp glow color.</summary>
    public bool SetupFogLightTable(ClassicFramebuffer? fb) => SetupFogLightTable(fb, false);

    /// <summary>Activates the fog shading table once per fog state, optionally preserving zeroed dark-row low indices.</summary>
    public bool SetupFogLightTable(ClassicFramebuffer? fb, bool preserveZeroPrefix)
    {
        EnsureTablesInitialized();
        ref var fogFlags = ref state.FogFlags;
        ref var flagSlot = ref (fogFlags.LevelFogFlags != 0 ? ref fogFlags.LevelFogFlags : ref fogFlags.OutdoorFogFlags);

        if ((flagSlot & LevelLightState.FogBuiltBit) != 0)
            return false;

        flagSlot |= LevelLightState.FogBuiltBit;

        if (fogFlags.LevelFogFlags != 0)
        {
            session.State.Carryover.Render.CarriedLevelFogFlags = fogFlags.LevelFogFlags;
            var weather = session.Geography.Weather;
            fogFlags.OutdoorFogFlags = weather.OutdoorFogWantedFlags != 0
                ? weather.OutdoorFogWantedFlags
                : (weather.IsOutdoorFog
                    ? (byte)(LevelLightState.OutdoorFogPresentBit
                        | ((session.Clock.SkyDay & 0x08) != 0 ? LevelLightState.OutdoorFogActiveBit : 0))
                    : (byte)0);
        }

        fogFlags.FogFillColor = LevelLightConstants.FogFillColorValue;
        state.Tables.ActiveLightTable = preserveZeroPrefix
            ? state.Tables.FogLightTable!
            : state.Tables.FogLightTable!.WithFullDarkRows(LevelLightConstants.FogFillColorValue);
        ApplyLampColorToPalette(LevelLightConstants.FogLampColor, fb);
        return true;
    }

    /// <summary>Restores the clear-weather shading table and clears fog-built state flags.</summary>
    public void ResetLightTableClear(ClassicFramebuffer? fb) => ResetLightTableClear(fb, false);

    /// <summary>Restores the clear-weather shading table, optionally preserving zeroed dark-row low indices.</summary>
    public void ResetLightTableClear(ClassicFramebuffer? fb, bool preserveZeroPrefix)
    {
        EnsureTablesInitialized();
        ref var fogFlags = ref state.FogFlags;

        if (!preserveZeroPrefix)
        {
            fogFlags.OutdoorFogFlags = 0;
            session.Geography.Weather.IsOutdoorFog = false;
            session.Geography.Weather.OutdoorFogWantedFlags = 0;
            state.DayCycle.SkyPaletteWindow = LevelLightState.InvalidKey;
        }
        else fogFlags.OutdoorFogFlags = (byte)(fogFlags.OutdoorFogFlags & ~LevelLightState.FogBuiltBit);

        fogFlags.FogFillColor = LevelLightConstants.ClearFillColor;
        state.Tables.ActiveLightTable = preserveZeroPrefix
            ? state.Tables.NormalLightTable!
            : state.Tables.NormalLightTable!.WithFullDarkRows(LevelLightConstants.ClearFillColor);
        var renderCarry = session.State.Carryover.Render;
        renderCarry.ActiveLightTableRemapPrimary = 0;
        renderCarry.ActiveLightTableRemapSecondary = 0;
        renderCarry.ActiveLightTableRow15OddByte = 0;

        if (fb != null && state.DayCycle.IsFullDaylight)
            ApplyLampColorToPalette(LevelLightConstants.DayLampColor, fb);
    }

    /// <summary>Restores the active shading table and dark/fog fill color without modifying fog state flags.</summary>
    public void RestoreLightTable(byte fillColor, bool preserveZeroPrefix)
    {
        EnsureTablesInitialized();
        ref var fogFlags = ref state.FogFlags;
        fogFlags.FogFillColor = fillColor;
        var baseTable = fillColor == LevelLightConstants.FogFillColorValue
            ? state.Tables.FogLightTable!
            : state.Tables.NormalLightTable!;
        state.Tables.ActiveLightTable = preserveZeroPrefix ? baseTable : baseTable.WithFullDarkRows(fillColor);
    }

    /// <summary>Restores clear light-table dark rows and invalidates water caches when returning from a subscreen.</summary>
    public void RebuildLightTableAfterSubscreen() => RebuildLightTableAfterSubscreen(true);

    /// <summary>Restores clear light-table dark rows and optionally invalidates water caches when returning from a subscreen.</summary>
    public void RebuildLightTableAfterSubscreen(bool invalidateWaterCache)
    {
        EnsureTablesInitialized();

        if (!state.IsFogActive && state.Tables.NormalLightTable != null)
            state.Tables.ActiveLightTable = state.Tables.NormalLightTable;
        else if (state.IsFogActive && state.Tables.FogLightTable != null)
            state.Tables.ActiveLightTable = state.Tables.FogLightTable;

        var renderCarry = session.State.Carryover.Render;
        renderCarry.ActiveLightTableRemapPrimary = 0;
        renderCarry.ActiveLightTableRemapSecondary = 0;
        renderCarry.ActiveLightTableRow15OddByte = !IsOutdoor ? (byte)0xE0 : (byte)0;

        if (!invalidateWaterCache)
            return;

        renderCarry.WaterBackdropCached = false;
        renderCarry.WaterFrame0OverflowOverlay = null;
        renderCarry.CachedWaterShadeRow = 0;
    }

    /// <summary>Remaps every byte in <paramref name="pixels"/> through the active light table.</summary>
    public void RemapPixels(Span<byte> pixels, int lightLevel)
    {
        var lut = ActiveLightTable;
        var row = Math.Clamp(lightLevel >> 8, 0, lut.RowCount - 1);
        var rowBase = row * LightTable.Columns;
        var entries = lut.Entries;

        for (var i = 0; i < pixels.Length; i++)
            pixels[i] = entries[rowBase + pixels[i]];
    }

    /// <summary>Loads a <c>.COL</c> palette file into 768 bytes of 6-bit VGA DAC RGB triplets.</summary>
    public bool LoadPaletteFile(string fileName, Span<byte> destRgb6)
    {
        if (destRgb6.Length < ArenaPalette.RawByteCount)
            throw new ArgumentException("Destination buffer must hold at least 768 bytes.", nameof(destRgb6));

        if (!content.IsLoaded || !content.Archive.TryReadAllBytes(fileName, out var raw))
            return false;

        if (raw.Length == ArenaPalette.RawByteCount)
        {
            raw.AsSpan(0, ArenaPalette.RawByteCount).CopyTo(destRgb6);
            return true;
        }

        if (raw.Length >= ArenaPalette.HeaderedColByteCount)
        {
            for (var i = 0; i < ArenaPalette.RawByteCount; i++)
                destRgb6[i] = (byte)(raw[8 + i] >> 2);

            return true;
        }

        return false;
    }

    /// <summary>Updates active lamp color and writes it into VGA DAC entry <c>0x71</c> if <paramref name="fb"/> is provided.</summary>
    public void ApplyLampColorToPalette(VgaRgb6 color, ClassicFramebuffer? fb)
    {
        state.SkyAssets.ActiveLampColor = color;
        fb?.SetPaletteEntryRgb6(LevelLightConstants.LampPaletteIndex, color.R, color.G, color.B);
    }

    /// <summary>Ensures daytime or dreary outdoor sky gradient palette is loaded for the active weather.</summary>
    public void EnsureSkyColorsLoaded()
    {
        var dreary = session.Geography.Weather.ActiveWeatherCode != WorldGeography.WeatherClear;
        ref var sky = ref state.SkyAssets;

        if (sky.SkyColorsLoaded && sky.SkyColorsDreary == dreary)
            return;

        sky.SkyColorsLoaded = true;
        sky.SkyColorsDreary = dreary;
        var skyAssets = content.Catalog.Tables.Domains.Media.Renderer.SkyAssets;
        LoadPaletteFile(dreary ? skyAssets.DrearySky : skyAssets.DaytimeSky, sky.SkyColorsRgb6);
        state.DayCycle.SkyPaletteWindow = LevelLightState.InvalidKey;
    }

    /// <summary>Loads morning (<c>DITHER.IMG</c>) or afternoon (<c>DITHER2.IMG</c>) 8x100 sky dither pattern.</summary>
    public void LoadSkyDitherPattern(bool afternoon)
    {
        var lighting = content.Catalog.Tables.Domains.Media.Renderer.Lighting;
        var raw = content.Archive.ReadAllBytes(afternoon ? lighting.DitherAfternoonName : lighting.DitherMorningName);
        var srcOffset = raw.Length >= LevelLightState.SkyDitherPatternBytes + ImgHeaderBytes ? ImgHeaderBytes : 0;
        var copyLen = Math.Min(LevelLightState.SkyDitherPatternBytes, raw.Length - srcOffset);
        state.SkyAssets.SkyDitherPattern.AsSpan().Clear();
        raw.AsSpan(srcOffset, copyLen).CopyTo(state.SkyAssets.SkyDitherPattern);
    }

    /// <summary>Loads the 128x128 16-bit outdoor fog noise map from the archive on first fog pass.</summary>
    public void EnsureFogNoiseLoaded()
    {
        ref var fog = ref state.Fog;

        if (fog.NoiseLoaded)
            return;

        fog.NoiseLoaded = true;
        var raw = content.Archive.ReadAllBytes(content.Catalog.Tables.Domains.Media.Renderer.Lighting.Fog.NoiseFileName);

        for (var i = 0; i < fog.NoiseMap.Length; i++)
            fog.NoiseMap[i] = BinaryPrimitives.ReadUInt16LittleEndian(raw.AsSpan(i * 2, 2));
    }

    private void LoadCatalogStaticTables()
    {
        var lighting = content.Catalog.Tables.Domains.Media.Renderer.Lighting;
        var lampRgb = lighting.TwilightLampRgb6;
        ref var tables = ref state.Tables;

        for (var i = 0; i < 16; i++)
        {
            tables.TwilightLightLevels[i] = lighting.TwilightLightLevels[i];
            var off = i * 3;
            tables.TwilightLampColors[i] = new(lampRgb[off], lampRgb[off + 1], lampRgb[off + 2]);
        }

        ref var fog = ref state.Fog;
        lighting.Fog.CornerBase.AsSpan().CopyTo(fog.CornerBase);
        fog.RayYScale = lighting.Fog.RayYScale;
        fog.ColRecip = lighting.Fog.ColRecip;
        var trig = content.Catalog.TrigTables;
        trig.Sine.AsSpan().CopyTo(tables.SinTable);
        trig.Cosine.AsSpan().CopyTo(tables.CosTable);
    }

    private void LoadLightTablesFromArchive()
    {
        var lighting = content.Catalog.Tables.Domains.Media.Renderer.Lighting;
        ref var tables = ref state.Tables;
        tables.NormalLightTable = LevelLightMath.BuildLightTable(
            content.Archive.ReadAllBytes(lighting.NormalLightTableName),
            LevelLightConstants.ClearFillColor);
        tables.FogLightTable = LevelLightMath.BuildLightTable(
            content.Archive.ReadAllBytes(lighting.FogLightTableName),
            LevelLightConstants.FogFillColorValue);
    }

    private void ClearDynamicSlots()
    {
        ref var lists = ref state.Lists;

        for (var i = 0; i < LevelLightConstants.MaxMovingLightSlots; i++)
            lists.MovingLightSlots[i] = new(LevelLightState.MovingSlotFreeX, 0, 0);

        lists.PackedMovingLightCount = 0;
    }

    private void SyncPlayerSlot()
    {
        var px = state.Camera.HasCameraLightPosOverride ? state.Camera.CameraLightX : (ushort)motor.Position.X;
        var py = state.Camera.HasCameraLightPosOverride ? state.Camera.CameraLightY : (ushort)motor.Position.Y;
        var radius = (ushort)Math.Clamp(state.Range.PlayerLightRadius, 0, ushort.MaxValue);
        ref var lists = ref state.Lists;
        lists.NearLights[0] = new(px, py, radius);

        if (lists.NearLightCount < 1)
            lists.NearLightCount = 1;
    }
}
