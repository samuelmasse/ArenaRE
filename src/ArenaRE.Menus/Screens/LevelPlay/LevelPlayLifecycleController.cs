namespace ArenaRE;

/// <summary>Handles <see cref="LevelPlayState"/> load/unload lifecycle, subscreen returns, and event hooks.</summary>
[Level]
public class LevelPlayLifecycleController(
    Log log,
    AppScreenHandoffState handoff,
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper,
    LevelPlayAudioController audioController,
    LevelPlayVisionReturnHandler visionReturn)
{
    /// <summary>Gets the active world session bound to this level.</summary>
    public WorldSession Session => session;

    /// <summary>Initializes gameplay state, restores screen handoffs, wires callbacks, and starts entry fade.</summary>
    public void Load()
    {
        runtime.Core.Timing.IsUnloaded = false;
        session.Player.Hud.HudPortraitDirty = true;
        FlushPendingSubstatePitTick();

        ref var lf = ref runtime.Core.LoadFlags;
        var skipFadeIn = lf.SkipFadeInOnNextLoad;
        lf.SkipFadeInOnNextLoad = false;
        var resumeSlowFadeIn = lf.UseSlowFadeInOnNextLoad;
        lf.UseSlowFadeInOnNextLoad = false;

        if (renderHelper.MenuHost.Overlay.IsModernUiOwningScreen && resumeSlowFadeIn)
        {
            skipFadeIn = true;
            resumeSlowFadeIn = false;
        }

        InitializePaletteAndClipBottom(skipFadeIn, resumeSlowFadeIn);
        WireRendererAndCombatCallbacks();
        runtime.ResetTransientOnLoad(sim.Combat.LowHpRedrawSerial, resumeSlowFadeIn);
        SyncEquippedWeaponOnLoad(lf.SkipAreaArrivalMusicOnNextLoad);
        RestoreSavedSubscreenPixels(skipFadeIn, resumeSlowFadeIn);

        renderHelper.MenuHost.Dissolve.Cancel();
        renderHelper.RenderHub.ModernRenderer?.ResetInterpolation();
        audioController.DrainAndDiscardSounds();
        ApplyInitialScreenTransition(skipFadeIn, resumeSlowFadeIn);

        audioController.SyncDetailLevel(renderHelper.RenderHub.Renderer3D.DetailRings);
        sim.Magic.OnTempWallChanged += HandleTempWallChanged;
        sim.Magic.OnPlayerSpellCast += HandlePlayerSpellCast;
        HandleArrivalMusicOnLoad();

        if (visionReturn.TryHandlePendingVisionReturn())
            return;

        log.Info(
            $"Entered 3D gameplay in '{session.Geography.Location.LocationName}' at tile "
            + $"({sim.Motor.TileX},{sim.Motor.TileY}) heading {sim.Motor.Heading}.");
    }

    /// <summary>Detaches callbacks and preserves cursor region when leaving active gameplay.</summary>
    public void Unload()
    {
        runtime.Core.Timing.IsUnloaded = true;
        var input = renderHelper.RenderHub.Input;

        if (input.ActiveCursorRegion >= 0)
            runtime.Core.CursorSave.SavedFadeCursorRegion = input.ActiveCursorRegion;

        sim.Magic.OnTempWallChanged -= HandleTempWallChanged;
        sim.Magic.OnPlayerSpellCast -= HandlePlayerSpellCast;
        var r3d = renderHelper.RenderHub.Renderer3D;
        r3d.OnActivateFlatCreature = null;
        r3d.ResolveHumanoidOutfit = null;
        input.ResetTransientState();
    }

    private void FlushPendingSubstatePitTick()
    {
        ref var rest = ref runtime.Modal.RestState;

        if (!rest.PendingSubstatePitTick)
            return;

        rest.PendingSubstatePitTick = false;
        rest.PendingTavernRestStepsRemaining = 0;
        runtime.Modal.DissolveFlags.PendingModalDissolveAction = null;

        if (rest.PendingRestClockMinuteTick)
        {
            rest.PendingRestClockMinuteTick = false;

            if (handoff.PendingPostLevelUpFatigueRestore is { } preRestFatigue)
            {
                handoff.PendingPostLevelUpFatigueRestore = null;
                var maxFatigue = Math.Max(1, session.Player.Vitals.Derived.Tiers.MaxFatigue);
                session.Player.Vitals.Fatigue = Math.Clamp(preRestFatigue, 0, maxFatigue);
            }

            sim.Simulation.StepDeferredClockMinuteTick();
        }

        session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame);
    }

    private void InitializePaletteAndClipBottom(bool skipFadeIn, bool resumeSlowFadeIn)
    {
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;
        var preserveExisting = (skipFadeIn || resumeSlowFadeIn) && runtime.Core.CursorFrame.HasRenderedWorldFrame;

        if (preserveExisting)
        {
            framebuffer.SetPaletteRgb6(bufs.DrawPage.PaletteRgb6);
            runtime.Core.CursorSave.ActiveClipBottom = ClassicFramebuffer.Height;
            return;
        }

        runtime.Core.CursorSave.ActiveClipBottom = sim.Grid.Meta.AreaKind == ArenaAreaKind.StartDungeon
            ? ClassicFramebuffer.Height
            : LevelClassicHudRenderer.HudTopY;

        if (renderHelper.MenuHost.Assets.WorldPalette != null)
            framebuffer.SetPalette(renderHelper.MenuHost.Assets.WorldPalette);

        renderHelper.RenderHub.SkyRenderer.PrepareAreaSkyOrPalette(framebuffer);
        bufs.DrawPage.SetPaletteRgb6(framebuffer.PaletteRgb6);
        framebuffer.Pixels.CopyTo(bufs.DrawPage.Pixels);
    }

    private void WireRendererAndCombatCallbacks()
    {
        var r3d = renderHelper.RenderHub.Renderer3D;

        if (sim.Grid.Meta.IsLoadedFromSave)
            r3d.FloorAnimState = 0xFF;

        r3d.OnActivateFlatCreature = sim.Ai.ActivateFlatCreature;
        r3d.ResolveHumanoidOutfit = sim.Ai.TryGetHumanoidOutfitInfo;
        r3d.StepEffectFlatsOnDraw = true;
        r3d.DeferViewShakeToPresent = true;
        r3d.DeferFogOverlayToPostPhysics = true;
        sim.Combat.DeferBloodSteppingToRenderer = true;
    }

    private void SyncEquippedWeaponOnLoad(bool skipArrivalMusic)
    {
        var equippedWeapon = session.Player.Pack.GetEquippedWeapon();
        var equippedWeaponType = equippedWeapon.IsOccupied ? equippedWeapon.RawType : (byte)0xFF;
        ref var timing = ref runtime.Core.Timing;

        if (!skipArrivalMusic || equippedWeaponType != timing.LastLoadedWeaponType)
        {
            timing.DosWeaponFrame = sim.Motor.IsWeaponDrawn ? LevelClassicHudRenderer.WeaponFrameReady : 0;
            timing.IsWeaponSwinging = false;
        }

        timing.LastLoadedWeaponType = equippedWeaponType;
        renderHelper.RenderHub.HudRenderer.ExplicitDosWeaponFrame = timing.DosWeaponFrame;
    }

    private void RestoreSavedSubscreenPixels(bool skipFadeIn, bool resumeSlowFadeIn)
    {
        ref var cs = ref runtime.Core.CursorSave;
        ref var cf = ref runtime.Core.CursorFrame;

        if (resumeSlowFadeIn && cs.HasSavedSubscreenRestore)
        {
            runtime.Buffers.SavedSubscreenRestorePixels.AsSpan().CopyTo(runtime.Buffers.WorldHudNoCursorPixels);
            cs.HasSavedSubscreenRestore = false;
            cf.HasRenderedWorldFrame = true;
            return;
        }

        if (!(skipFadeIn || resumeSlowFadeIn))
            cf.HasRenderedWorldFrame = false;
    }

    private void ApplyInitialScreenTransition(bool skipFadeIn, bool resumeSlowFadeIn)
    {
        if (handoff.PendingSaveLoadResumePixels is { } saveLoadBanner)
        {
            ApplySaveLoadResumeBanner(saveLoadBanner);
            return;
        }

        if (skipFadeIn)
        {
            ApplySkipFadeInResume();
            return;
        }

        if (resumeSlowFadeIn)
        {
            BeginSlowRestoreFadeIn();
            return;
        }

        var flags = session.State.Flags;
        var areaKind = sim.Grid.Meta.AreaKind;
        var clearFullForEntry = (areaKind == ArenaAreaKind.Interior && flags.PendingEntryBoxTextId >= 0)
            || (areaKind == ArenaAreaKind.Dungeon && (flags.GameFlags & 0x0080) == 0)
            || (areaKind == ArenaAreaKind.StartDungeon
                && session.Geography.Location.ActiveMifName.Equals("IMPPAL.MIF", StringComparison.OrdinalIgnoreCase))
            || (areaKind == ArenaAreaKind.City
                && ((flags.GameFlags & 0x0800) != 0
                    || session.Quests.GameCompleted
                    || !string.IsNullOrEmpty(flags.PendingTownWelcomeText)));
        renderHelper.StartSplitPaletteUpload(clearFullForEntry);
    }

    private void ApplySaveLoadResumeBanner(byte[] saveLoadBanner)
    {
        handoff.PendingSaveLoadResumePixels = null;
        var framebuffer = renderHelper.MenuHost.Screen;
        var render = renderHelper.RenderHub;
        render.SkyRenderer.UpdateSkyColors(framebuffer);
        render.SkyRenderer.UpdateOutdoorLight(framebuffer);
        runtime.Buffers.DrawPage.SetPaletteRgb6(framebuffer.PaletteRgb6);
        saveLoadBanner.AsSpan().CopyTo(framebuffer.Pixels);
        renderHelper.RenderHudOverlaysPreservingWeapon(
            framebuffer,
            render.Input.CursorPosition,
            true,
            -1,
            HudRenderOptions.OverlaysOnly);
        LevelPlayWorldLookup.ClearRow146(framebuffer);
        framebuffer.Pixels.CopyTo(runtime.Buffers.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;
        runtime.Buffers.Fade.Reset();
    }

    private void ApplySkipFadeInResume()
    {
        runtime.Buffers.Fade.Reset();

        if (handoff.PendingResumeTopOverlayPixels is { } topOverlay)
        {
            handoff.PendingResumeTopOverlayPixels = null;
            var topBytes = Math.Min(topOverlay.Length, (LevelClassicHudRenderer.HudTopY - 1) * ClassicFramebuffer.Width);
            topOverlay.AsSpan(0, topBytes).CopyTo(runtime.Buffers.WorldHudNoCursorPixels);
        }

        if (runtime.Core.CursorSave.SavedFadeCursorRegion >= 0)
            renderHelper.RenderHub.Input.RestoreCursorRegion(runtime.Core.CursorSave.SavedFadeCursorRegion);
    }

    private void BeginSlowRestoreFadeIn()
    {
        var render = renderHelper.RenderHub;
        render.LightEngine.RebuildLightTableAfterSubscreen();
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        var wasRestPortraitFrozen = render.HudRenderer.FreezePortraitRecovery;
        runtime.Buffers.Fade.StartFadeIn(
            ClassicPaletteFade.DefaultFadeInSteps,
            ClassicPaletteFade.FastFadeRetraces,
            onComplete: () => CompleteSlowRestoreFadeIn(wasRestPortraitFrozen));
    }

    private void CompleteSlowRestoreFadeIn(bool wasRestPortraitFrozen)
    {
        var render = renderHelper.RenderHub;
        var framebuffer = renderHelper.MenuHost.Screen;
        render.HudRenderer.FreezePortraitRecovery = false;
        session.Player.Hud.HudPortraitDirty = true;
        ref var cs = ref runtime.Core.CursorSave;

        if (cs.SavedFadeCursorRegion >= 0)
        {
            runtime.Core.CursorFrame.SuppressCursorUntilNextTick = false;
            render.Input.RestoreCursorRegion(cs.SavedFadeCursorRegion);
        }

        runtime.Buffers.WorldHudNoCursorPixels.AsSpan().CopyTo(framebuffer.Pixels);
        var skipHudBars = handoff.SkipHudBarsOnNextResume;
        handoff.SkipHudBarsOnNextResume = false;
        var liveLevelUp = cs.IsLiveLevelUpReturn;
        cs.IsLiveLevelUpReturn = false;
        var liveLevelUpInterfaceRedraw = cs.PendingLiveLevelUpInterfaceRedraw;
        cs.PendingLiveLevelUpInterfaceRedraw = false;

        if (handoff.PendingPostLevelUpFatigueRestore is { } savedPostLevelUpFatigue)
        {
            handoff.PendingPostLevelUpFatigueRestore = null;
            var maxFatigue = Math.Max(1, session.Player.Vitals.Derived.Tiers.MaxFatigue);
            session.Player.Vitals.Fatigue = Math.Clamp(savedPostLevelUpFatigue, 0, maxFatigue);
        }

        sim.ClockAndRest.FlushDeferredPostLevelUpFatigue();

        if (!skipHudBars || wasRestPortraitFrozen || liveLevelUpInterfaceRedraw)
            render.HudRenderer.DrawHudPanelAndBars(framebuffer);

        renderHelper.RenderHudOverlaysPreservingWeapon(
            framebuffer,
            render.Input.CursorPosition,
            true,
            cs.SavedFadeCursorRegion,
            HudRenderOptions.OverlaysOnly);

        if (!skipHudBars || liveLevelUp)
            LevelPlayWorldLookup.ClearRow146(framebuffer);

        framebuffer.Pixels.CopyTo(runtime.Buffers.WorldHudNoCursorPixels);
    }

    private void HandleArrivalMusicOnLoad()
    {
        ref var lf = ref runtime.Core.LoadFlags;
        var skipArrivalMusic = lf.SkipAreaArrivalMusicOnNextLoad;
        lf.SkipAreaArrivalMusicOnNextLoad = false;
        var wasJustLoadedFromSave = (session.State.Flags.PendingFlags & 0x4000) != 0;

        if (wasJustLoadedFromSave)
        {
            session.State.Flags.PendingFlags = (ushort)(session.State.Flags.PendingFlags & ~0x4000);
            sim.Ai.FrameCounter = 1;
        }

        if (!skipArrivalMusic)
            audioController.PlayArrivalMusic(wasJustLoadedFromSave);
    }

    private void HandleTempWallChanged(int tileX, int tileY, bool isCreateWall, int durationTicks) =>
        renderHelper.RenderHub.Renderer3D.AddTempWallAnim(tileX, tileY, isCreateWall, durationTicks);

    private void HandlePlayerSpellCast(int elementIndex)
    {
        ref var timing = ref runtime.Core.Timing;
        timing.DosWeaponFrame = LevelClassicHudRenderer.WeaponFrameDrawStart;
        timing.WeaponClassNeedsReloadAfterCast = true;
        renderHelper.RenderHub.HudRenderer.TriggerSpellCastAnim(elementIndex);
    }
}
