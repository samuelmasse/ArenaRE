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

        if (!handoff.PreserveHudPortraitOnNextResume)
            session.Player.Hud.HudPortraitDirty = true;

        FlushPendingSubstatePitTick();

        ref var lf = ref runtime.Core.LoadFlags;
        var skipFadeIn = lf.SkipFadeInOnNextLoad;
        lf.SkipFadeInOnNextLoad = false;
        var resumeSlowFadeIn = lf.UseSlowFadeInOnNextLoad;
        lf.UseSlowFadeInOnNextLoad = false;

        var skippedSlowRestoreForModern = (renderHelper.MenuHost.IsModernUiActive
                || renderHelper.MenuHost.Overlay.IsModernUiOwningScreen)
            && resumeSlowFadeIn;

        if (skippedSlowRestoreForModern)
        {
            skipFadeIn = true;
            resumeSlowFadeIn = false;
        }

        if (!skipFadeIn && !resumeSlowFadeIn)
        {
            lf.IsInteriorLevelUpSuppressed = sim.Grid.Meta.AreaKind == ArenaAreaKind.Interior
                && session.Geography.Place.BuildingKind is WorldGeography.BuildingKindPalace
                    or WorldGeography.BuildingKindTemple
                    or WorldGeography.BuildingKindEquipmentStore
                    or WorldGeography.BuildingKindMagesGuild;
            session.State.Flags.UiFlags =
                (ushort)(session.State.Flags.UiFlags & ~LevelPlayFramePresenter.UiFlagQuestNoticeShown);
            session.State.Flags.PendingFlags =
                (ushort)(session.State.Flags.PendingFlags & ~LevelPlayFramePresenter.PendingFlagQuestScene);
        }

        InitializePaletteAndClipBottom(skipFadeIn, resumeSlowFadeIn);
        WireRendererAndCombatCallbacks();
        runtime.ResetTransientOnLoad(sim.Combat.LowHpRedrawSerial, resumeSlowFadeIn);
        SyncEquippedWeaponOnLoad(lf.SkipAreaArrivalMusicOnNextLoad);
        RestoreSavedSubscreenPixels(skipFadeIn, resumeSlowFadeIn);

        renderHelper.MenuHost.Dissolve.Cancel();

        if (!skipFadeIn && !resumeSlowFadeIn)
            renderHelper.RenderHub.ModernRenderer?.ResetInterpolation(resetPitch: true);
        audioController.DrainAndDiscardSounds();
        var hadSaveLoadResumeBanner = !renderHelper.MenuHost.IsModernUiActive && handoff.PendingSaveLoadResumePixels != null;
        ApplyInitialScreenTransition(skipFadeIn, resumeSlowFadeIn, skippedSlowRestoreForModern);

        audioController.SyncDetailLevel(renderHelper.RenderHub.Renderer3D.DetailRings);
        sim.Magic.OnTempWallChanged += HandleTempWallChanged;
        sim.Magic.OnPlayerSpellCast += HandlePlayerSpellCast;
        HandleArrivalMusicOnLoad(hadSaveLoadResumeBanner);

        if (handoff.PendingTravelCursorHandoff is { ArrowMoveSavedMouseY: not null } travelHandoff)
        {
            handoff.PendingTravelCursorHandoff = null;

            if (!renderHelper.MenuHost.IsModernUiActive)
                renderHelper.RenderHub.Input.SetPendingCursorOverride(travelHandoff.SavedHudCursorPos, travelHandoff.RawCursorAtDeparture);
        }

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

        if (rest.PendingTavernRestHours <= 0)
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

            if (handoff.PendingPostLevelUpSpRestore is { } preRestSp)
            {
                handoff.PendingPostLevelUpSpRestore = null;
                session.Player.Vitals.Sp = Math.Clamp(preRestSp, 0, session.Player.Vitals.MaxSp);
            }

            sim.Simulation.StepDeferredClockMinuteTick();
        }

        session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame);
    }

    private void InitializePaletteAndClipBottom(bool skipFadeIn, bool resumeSlowFadeIn)
    {
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;

        if (runtime.Modal.StoryState.PendingAfterJagarWarningRestore
            && runtime.Core.CursorSave.HasSavedSubscreenRestore)
        {
            framebuffer.SetPaletteRgb6(bufs.DrawPage.PaletteRgb6);
            return;
        }

        var preserveExisting = (skipFadeIn || resumeSlowFadeIn) && runtime.Core.CursorFrame.HasRenderedWorldFrame;

        if (preserveExisting)
        {
            session.State.Carryover.StaleColumnListActors.Clear();
            framebuffer.SetPaletteRgb6(bufs.DrawPage.PaletteRgb6);

            if (resumeSlowFadeIn || handoff.PendingSaveLoadResumePixels == null)
                runtime.Core.CursorSave.ActiveClipBottom = ClassicFramebuffer.Height;

            return;
        }

        var hasFullScreenClip = sim.Grid.Meta.AreaKind == ArenaAreaKind.StartDungeon || sim.Grid.Meta.IsLoadedFromSave;
        runtime.Core.CursorSave.ActiveClipBottom = hasFullScreenClip
            ? ClassicFramebuffer.Height
            : LevelClassicHudRenderer.HudTopY;

        if (renderHelper.MenuHost.Assets.WorldPalette != null)
            framebuffer.SetPalette(renderHelper.MenuHost.Assets.WorldPalette);

        if (!visionReturn.HasPendingVisionReturn)
            renderHelper.RenderHub.SkyRenderer.PrepareAreaSkyOrPalette(framebuffer);

        bufs.DrawPage.SetPaletteRgb6(framebuffer.PaletteRgb6);

        if (!visionReturn.HasPendingVisionReturn)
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
        r3d.DeferOutdoorLightToPostRender = true;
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
            runtime.Core.LoadFlags.HasPreviewOnlyFrame = false;
            return;
        }

        if (!(skipFadeIn || resumeSlowFadeIn))
        {
            cf.HasRenderedWorldFrame = false;
            runtime.Core.LoadFlags.HasPreviewOnlyFrame = false;
        }
    }

    private void ApplyInitialScreenTransition(bool skipFadeIn, bool resumeSlowFadeIn, bool skippedSlowRestoreForModern)
    {
        if (handoff.PendingSaveLoadResumePixels is { } saveLoadBanner)
        {
            if (renderHelper.MenuHost.IsModernUiActive)
                handoff.PendingSaveLoadResumePixels = null;
            else
            {
                ApplySaveLoadResumeBanner(saveLoadBanner);
                return;
            }
        }

        if (skipFadeIn)
        {
            ApplySkipFadeInResume(skippedSlowRestoreForModern);
            return;
        }

        if (resumeSlowFadeIn)
        {
            BeginSlowRestoreFadeIn();
            return;
        }

        var flags = session.State.Flags;
        var areaKind = sim.Grid.Meta.AreaKind;
        var clearFullForEntry = (areaKind == ArenaAreaKind.Interior
                && (flags.PendingEntryBoxTextId >= 0
                    || session.Geography.Place.BuildingKind is WorldGeography.BuildingKindCrypt or WorldGeography.BuildingKindTower))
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
        runtime.Core.LoadFlags.HasPreviewOnlyFrame = false;
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;
        runtime.Core.ModernHold.HoldOpaqueVramUntilNextTick = true;
        runtime.Buffers.Fade.Reset();
    }

    private void ApplySkipFadeInResume(bool flushSlowRestoreSideEffects)
    {
        runtime.Buffers.Fade.Reset();

        if (flushSlowRestoreSideEffects)
            FlushModernSubscreenRestoreState();

        if (handoff.PendingResumeTopOverlayPixels is { } topOverlay)
        {
            handoff.PendingResumeTopOverlayPixels = null;

            if (!renderHelper.MenuHost.IsModernUiActive)
            {
                var topBytes = Math.Min(topOverlay.Length, (LevelClassicHudRenderer.HudTopY - 1) * ClassicFramebuffer.Width);
                topOverlay.AsSpan(0, topBytes).CopyTo(runtime.Buffers.WorldHudNoCursorPixels);
            }
        }

        if (handoff.RedrawHudOnSkipFadeInResume && runtime.Core.CursorFrame.HasRenderedWorldFrame)
        {
            runtime.Core.LoadFlags.IsInteriorLevelUpSuppressed = false;
            handoff.RedrawHudOnSkipFadeInResume = false;
            var framebuffer = renderHelper.MenuHost.Screen;
            runtime.Buffers.WorldHudNoCursorPixels.AsSpan().CopyTo(framebuffer.Pixels);
            renderHelper.RenderHub.HudRenderer.DrawHudPanelAndBars(framebuffer);
            renderHelper.RenderHub.SkyRenderer.ResetWeatherDrops();
            renderHelper.RenderHub.HudRenderer.DrawPartyFaces(framebuffer);
            framebuffer.Pixels.CopyTo(runtime.Buffers.WorldHudNoCursorPixels);
        }
        else handoff.RedrawHudOnSkipFadeInResume = false;

        if (runtime.Core.CursorSave.SavedFadeCursorRegion >= 0)
            renderHelper.RenderHub.Input.RestoreCursorRegion(runtime.Core.CursorSave.SavedFadeCursorRegion);
    }

    private void FlushModernSubscreenRestoreState()
    {
        var render = renderHelper.RenderHub;
        render.LightEngine.RebuildLightTableAfterSubscreen();
        var preservePortrait = handoff.PreserveHudPortraitOnNextResume;
        handoff.PreserveHudPortraitOnNextResume = false;
        render.HudRenderer.FreezePortraitRecovery = false;

        if (!preservePortrait)
            session.Player.Hud.HudPortraitDirty = true;

        handoff.SkipHudBarsOnNextResume = false;
        runtime.Core.CursorSave.IsLiveLevelUpReturn = false;
        runtime.Core.CursorSave.PendingLiveLevelUpInterfaceRedraw = false;
        runtime.Modal.ModalCursor.ModalOpenCursorRegion = -1;

        if (handoff.PendingPostLevelUpFatigueRestore is { } savedPostLevelUpFatigue)
        {
            handoff.PendingPostLevelUpFatigueRestore = null;
            var maxFatigue = Math.Max(1, session.Player.Vitals.Derived.Tiers.MaxFatigue);
            session.Player.Vitals.Fatigue = Math.Clamp(savedPostLevelUpFatigue, 0, maxFatigue);
        }

        if (handoff.PendingPostLevelUpSpRestore is { } savedModernPostLevelUpSp)
        {
            handoff.PendingPostLevelUpSpRestore = null;
            session.Player.Vitals.Sp = Math.Clamp(savedModernPostLevelUpSp, 0, session.Player.Vitals.MaxSp);
        }

        sim.ClockAndRest.FlushDeferredPostLevelUpFatigue();
    }

    private void BeginSlowRestoreFadeIn()
    {
        var render = renderHelper.RenderHub;
        render.LightEngine.RebuildLightTableAfterSubscreen();
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.LoadFlags.HasPreviewOnlyFrame = false;
        var wasRestPortraitFrozen = render.HudRenderer.IsPortraitFrozenAtLowHp;
        runtime.Buffers.Fade.StartFadeIn(
            ClassicPaletteFade.DefaultFadeInSteps,
            ClassicPaletteFade.FastFadeRetraces,
            onComplete: () => CompleteSlowRestoreFadeIn(wasRestPortraitFrozen));
    }

    private void CompleteSlowRestoreFadeIn(bool wasRestPortraitFrozen)
    {
        var render = renderHelper.RenderHub;
        var framebuffer = renderHelper.MenuHost.Screen;
        var preservePortrait = handoff.PreserveHudPortraitOnNextResume;
        handoff.PreserveHudPortraitOnNextResume = false;
        render.HudRenderer.FreezePortraitRecovery = false;

        if (!preservePortrait)
            session.Player.Hud.HudPortraitDirty = true;

        ref var cs = ref runtime.Core.CursorSave;
        var liveLevelUp = cs.IsLiveLevelUpReturn;
        cs.IsLiveLevelUpReturn = false;
        var liveLevelUpInterfaceRedraw = cs.PendingLiveLevelUpInterfaceRedraw;
        cs.PendingLiveLevelUpInterfaceRedraw = false;
        ref var mc = ref runtime.Modal.ModalCursor;
        var hasDeferredClickCursor = liveLevelUp
            && mc.ModalOpenCursorRegion >= 0
            && mc.ModalOpenCursorPos.Y < LevelClassicHudRenderer.HudTopY;

        if (cs.SavedFadeCursorRegion >= 0)
        {
            if (!hasDeferredClickCursor)
                runtime.Core.CursorFrame.SuppressCursorUntilNextTick = false;

            render.Input.RestoreCursorRegion(cs.SavedFadeCursorRegion);
        }

        runtime.Buffers.WorldHudNoCursorPixels.AsSpan().CopyTo(framebuffer.Pixels);
        var skipHudBars = handoff.SkipHudBarsOnNextResume;
        handoff.SkipHudBarsOnNextResume = false;

        if (handoff.PendingPostLevelUpFatigueRestore is { } savedPostLevelUpFatigue)
        {
            handoff.PendingPostLevelUpFatigueRestore = null;
            var maxFatigue = Math.Max(1, session.Player.Vitals.Derived.Tiers.MaxFatigue);
            session.Player.Vitals.Fatigue = Math.Clamp(savedPostLevelUpFatigue, 0, maxFatigue);
        }

        if (handoff.PendingPostLevelUpSpRestore is { } savedPostLevelUpSp)
        {
            handoff.PendingPostLevelUpSpRestore = null;
            session.Player.Vitals.Sp = Math.Clamp(savedPostLevelUpSp, 0, session.Player.Vitals.MaxSp);
        }

        sim.ClockAndRest.FlushDeferredPostLevelUpFatigue();

        if (!skipHudBars || wasRestPortraitFrozen || liveLevelUpInterfaceRedraw)
        {
            render.HudRenderer.DrawHudPanelAndBars(framebuffer);
            render.SkyRenderer.ResetWeatherDrops();
        }

        if (liveLevelUp)
        {
            renderHelper.RenderHudOverlaysWithoutWeapon(
                framebuffer, render.Input.CursorPosition, true, cs.SavedFadeCursorRegion, HudRenderOptions.OverlaysOnly);
        }
        else
        {
            renderHelper.RenderHudOverlaysPreservingWeapon(
                framebuffer, render.Input.CursorPosition, true, cs.SavedFadeCursorRegion, HudRenderOptions.OverlaysOnly);
        }

        if (!skipHudBars || liveLevelUp)
            LevelPlayWorldLookup.ClearRow146(framebuffer);

        if (hasDeferredClickCursor)
        {
            render.HudRenderer.DrawCursorOverlay(framebuffer, mc.ModalOpenCursorPos, mc.ModalOpenCursorRegion);
            mc.ModalOpenCursorRegion = -1;
        }

        framebuffer.Pixels.CopyTo(runtime.Buffers.WorldHudNoCursorPixels);
    }

    private void HandleArrivalMusicOnLoad(bool hadSaveLoadResumeBanner)
    {
        ref var lf = ref runtime.Core.LoadFlags;
        var skipArrivalMusic = lf.SkipAreaArrivalMusicOnNextLoad;
        lf.SkipAreaArrivalMusicOnNextLoad = false;
        var wasJustLoadedFromSave = (session.State.Flags.PendingFlags & 0x4000) != 0;

        if (wasJustLoadedFromSave)
        {
            session.State.Flags.PendingFlags = (ushort)(session.State.Flags.PendingFlags & ~0x4000);

            if (hadSaveLoadResumeBanner)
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
