namespace ArenaRE;

/// <summary>Synchronizes trig tables, level transitions, and PIT-rate visual effect ticks for 3D rendering.</summary>
[Level]
public class LevelRenderFrameSync(
    AppArenaContent content,
    WorldSession session,
    LevelVoxelGrid grid,
    LevelClassicSkyRenderer skyRenderer,
    LevelClassicRasterizer rasterizer,
    LevelRenderState state,
    LevelRenderPicker picker)
{
    /// <summary>Gets the projected destination height of the most recently drawn billboard sprite surviving viewport culling.</summary>
    public ushort LastSpriteDstHeight => rasterizer.LastSpriteDstHeight;

    /// <summary>Resets the per-frame billboard sprite-height tracking marker.</summary>
    public void ResetSpriteDstHeightUpdated() => rasterizer.ResetSpriteDstHeightUpdated();

    /// <summary>Copies the rendered sprite destination height into session carryover when any sprite was drawn.</summary>
    public void SyncCarriedEditBlink()
    {
        if (rasterizer.SpriteDstHeightUpdated)
            session.State.Carryover.Render.CarriedEditBlink = rasterizer.LastSpriteDstHeight;
    }

    /// <summary>Loads rasterizer trig lookup tables from catalog data on first render.</summary>
    public void EnsureTablesLoaded()
    {
        if (state.Sync.TablesLoaded)
            return;

        state.Sync.TablesLoaded = true;
        rasterizer.LoadTrigTables(content);
    }

    /// <summary>Invalidates transposed wall caches and temporary walls when the active level descriptor changes.</summary>
    public void SyncLevelChangeState()
    {
        if (ReferenceEquals(state.Sync.CachedLevelInf, grid.Meta.Inf)
            && state.Sync.CachedAreaKind == grid.Meta.AreaKind
            && state.Sync.CachedMapSize == grid.Meta.MapSize)
            return;

        var isInitialLoad = state.Sync.CachedLevelInf == null;
        state.Sync.CachedLevelInf = grid.Meta.Inf;
        state.Sync.CachedAreaKind = grid.Meta.AreaKind;
        state.Sync.CachedMapSize = grid.Meta.MapSize;
        state.TexCache.ColMajorSourceRef.AsSpan().Clear();
        picker.ClearTempWallAnims();

        if (isInitialLoad)
            state.TexCache.FloorAnimState = grid.Meta.IsLoadedFromSave ? (byte)0xFF : (byte)1;
    }

    /// <summary>Advances implicit effect ticks from clock PIT progression when external <see cref="StepEffects"/> is not driving.</summary>
    public void SyncImplicitPitTicks()
    {
        rasterizer.SetSubscreenRelocatedPlanes(session.State.Carryover.Render.SubscreenRelocatedPlanes);

        if (session.State.Carryover.Render.ScalerStackClobbered)
        {
            session.State.Carryover.Render.ScalerStackClobbered = false;
            rasterizer.NotifyScalerStackClobbered();
        }
        var curTicks = session.Clock.PitTicks;

        if (state.Sync.LastSyncedPitTicks < 0)
        {
            state.Sync.LastSyncedPitTicks = curTicks;
            return;
        }

        var delta = curTicks - state.Sync.LastSyncedPitTicks;
        state.Sync.LastSyncedPitTicks = curTicks;

        if (state.Sync.ExternalStepEffectsUsed || delta <= 0)
            return;

        var steps = (int)Math.Min(delta, 8);

        for (var i = 0; i < steps; i++)
            picker.AdvanceOneEffectTick();
    }

    /// <summary>Advances outdoor weather, lightning, and temporary wall dissolve timers by <paramref name="deltaSeconds"/>.</summary>
    public void StepEffects(double deltaSeconds)
    {
        state.Sync.ExternalStepEffectsUsed = true;
        skyRenderer.StepWeather(deltaSeconds);

        if (deltaSeconds <= 0.0)
            return;

        state.Sync.EffectsTickAccum += Math.Min(deltaSeconds, 0.25);

        while (state.Sync.EffectsTickAccum >= LevelRenderConstants.SecondsPerPitTick)
        {
            state.Sync.EffectsTickAccum -= LevelRenderConstants.SecondsPerPitTick;
            picker.AdvanceOneEffectTick();
        }
    }
}
