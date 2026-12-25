namespace ArenaRE;

/// <summary>Executes level-entry palette uploads, save-load banners, subscreen restore fades, and handoff flushes.</summary>
[Level]
public class LevelPlayResumeTransitionHandler(
    AppScreenHandoffState handoff,
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper)
{
    /// <summary>Gets the shared cross-screen handoff container.</summary>
    public AppScreenHandoffState Handoff => handoff;

    /// <summary>Flushes any queued substate PIT tick and deferred post-rest clock minute tick on level load.</summary>
    public void FlushPendingSubstatePitTick()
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
            RestorePendingPostLevelUpVitals();
            sim.Simulation.StepDeferredClockMinuteTick();
        }

        session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame);
    }

    /// <summary>Applies the travel-map departure cursor override when returning from the Travel Map.</summary>
    public void ApplyTravelCursorHandoff()
    {
        if (handoff.PendingTravelCursorHandoff is not { ArrowMoveSavedMouseY: not null } travelHandoff)
            return;

        handoff.PendingTravelCursorHandoff = null;

        if (!renderHelper.MenuHost.IsModernUiActive)
        {
            renderHelper.RenderHub.Input.SetPendingCursorOverride(
                travelHandoff.SavedHudCursorPos, travelHandoff.RawCursorAtDeparture);
        }
    }

    /// <summary>Dispatches save-load banner resume, skip-fade resume, slow restore fade-in, or initial split palette upload.</summary>
    public void ApplyInitialScreenTransition(
        bool skipFadeIn, bool resumeSlowFadeIn, bool skippedSlowRestoreForModern, Action? onUploadComplete)
    {
        var holdCursorUntilNextTick = handoff.HoldCursorUntilNextTickOnResume;
        handoff.HoldCursorUntilNextTickOnResume = false;

        if (handoff.PendingSaveLoadResumePixels is { } saveLoadBanner)
        {
            if (renderHelper.MenuHost.IsModernUiActive)
                handoff.PendingSaveLoadResumePixels = null;
            else
            {
                ApplySaveLoadResumeBanner(saveLoadBanner, !skipFadeIn);
                return;
            }
        }

        if (skipFadeIn)
        {
            ApplySkipFadeInResume(skippedSlowRestoreForModern, holdCursorUntilNextTick);
            return;
        }

        if (resumeSlowFadeIn)
        {
            BeginSlowRestoreFadeIn();
            return;
        }

        var flags = session.State.Flags;
        var areaKind = sim.Grid.Meta.AreaKind;
        var clearFullForEntry = runtime.Modal.RestState.PendingTavernRestStepsRemaining > 0
            || (areaKind == ArenaAreaKind.Interior
                && (flags.PendingEntryBoxTextId >= 0
                    || session.Geography.Place.IsBrokenIn
                    || session.Geography.Place.BuildingKind is WorldGeography.BuildingKindCrypt
                        or WorldGeography.BuildingKindTower
                        or WorldGeography.BuildingKindHouse
                        or WorldGeography.BuildingKindNobleHouse))
            || (areaKind == ArenaAreaKind.Dungeon && (flags.GameFlags & 0x0080) == 0)
            || (areaKind == ArenaAreaKind.StartDungeon
                && session.Geography.Location.ActiveMifName.Equals("IMPPAL.MIF", StringComparison.OrdinalIgnoreCase))
            || (areaKind == ArenaAreaKind.City
                && ((flags.GameFlags & 0x0800) != 0
                    || session.Quests.GameCompleted
                    || !string.IsNullOrEmpty(flags.PendingTownWelcomeText)));
        var preserveExistingHud = !clearFullForEntry && handoff.PreserveHudPortraitOnNextResume;
        handoff.PreserveHudPortraitOnNextResume = false;
        renderHelper.StartSplitPaletteUpload(clearFullForEntry, preserveExistingHud, onUploadComplete);
    }

    private void ApplySaveLoadResumeBanner(byte[] saveLoadBanner, bool isFreshLoad)
    {
        handoff.PendingSaveLoadResumePixels = null;
        session.State.Carryover.Render.CarriedEditBlink = handoff.CarriedEditBlink;
        var framebuffer = renderHelper.MenuHost.Screen;
        var render = renderHelper.RenderHub;
        render.SkyRenderer.UpdateSkyColors(framebuffer);
        render.SkyRenderer.UpdateOutdoorLight(framebuffer);
        runtime.Buffers.DrawPage.SetPaletteRgb6(framebuffer.PaletteRgb6);
        saveLoadBanner.AsSpan().CopyTo(framebuffer.Pixels);

        if (isFreshLoad && sim.Grid.Meta.IsLoadedFromSave)
        {
            render.HudRenderer.DrawHudPanelAndBars(framebuffer);
            render.SkyRenderer.ResetWeatherDrops();
        }

        renderHelper.RenderHudOverlaysPreservingWeapon(
            framebuffer, render.Input.CursorPosition, true, -1, HudRenderOptions.OverlaysOnly);
        LevelPlayWorldLookup.ClearRow146(framebuffer);
        render.Renderer3D.CommitPendingDetailRings();

        if (handoff.PendingSaveLoadResumeCursor is { } savedCursor)
        {
            handoff.PendingSaveLoadResumeCursor = null;
            render.HudRenderer.DrawCursorOverlay(framebuffer, savedCursor.Pos, savedCursor.Region);
        }

        framebuffer.Pixels.CopyTo(runtime.Buffers.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.LoadFlags.HasPreviewOnlyFrame = false;
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;
        runtime.Core.ModernHold.HoldOpaqueVramUntilNextTick = true;
        runtime.Buffers.Fade.Reset();
    }

    private void ApplySkipFadeInResume(bool flushSlowRestoreSideEffects, bool holdCursorUntilNextTick)
    {
        runtime.Buffers.Fade.Reset();
        if (flushSlowRestoreSideEffects) FlushModernSubscreenRestoreState();

        if (handoff.PendingResumeTopOverlayPixels is { } topOverlay)
        {
            handoff.PendingResumeTopOverlayPixels = null;

            if (!renderHelper.MenuHost.IsModernUiActive)
            {
                var topBytes = Math.Min(topOverlay.Length, (LevelClassicHudRenderer.HudTopY - 1) * ClassicFramebuffer.Width);
                topOverlay.AsSpan(0, topBytes).CopyTo(runtime.Buffers.WorldHudNoCursorPixels);
                runtime.Core.ModernHold.HoldOpaqueVramUntilNextTick = true;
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
            var camTile = new Vec2i(sim.Motor.CameraPosition.X >> 7, sim.Motor.CameraPosition.Y >> 7);
            renderHelper.RenderHub.HudRenderer.DrawEffectMessage(framebuffer, camTile);
            sim.Motor.Messages.StepEffectMessageTimer();
            framebuffer.Pixels.CopyTo(runtime.Buffers.WorldHudNoCursorPixels);
        }
        else handoff.RedrawHudOnSkipFadeInResume = false;

        if (runtime.Core.CursorSave.SavedFadeCursorRegion >= 0)
            renderHelper.RenderHub.Input.RestoreCursorRegion(runtime.Core.CursorSave.SavedFadeCursorRegion);

        if (holdCursorUntilNextTick && !renderHelper.MenuHost.IsModernUiActive)
            renderHelper.RenderHub.Input.HoldCursorUntilNextTick(
                runtime.Core.CursorSave.SavedFadeCursorPos,
                runtime.Core.CursorSave.SavedFadeCursorRegion,
                renderHelper.MenuHost.CursorPosition);
    }

    private void FlushModernSubscreenRestoreState()
    {
        var render = renderHelper.RenderHub;
        var preserveWaterCache = handoff.PreserveWaterCacheOnNextResume;
        handoff.PreserveWaterCacheOnNextResume = false;
        render.LightEngine.RebuildLightTableAfterSubscreen(!preserveWaterCache);
        var preservePortrait = handoff.PreserveHudPortraitOnNextResume;
        handoff.PreserveHudPortraitOnNextResume = false;
        render.HudRenderer.FreezePortraitRecovery = false;

        if (!preservePortrait)
            session.Player.Hud.HudPortraitDirty = true;

        handoff.SkipHudBarsOnNextResume = false;
        runtime.Core.CursorSave.PendingPostSubscreenFogOverlay = false;
        runtime.Core.CursorSave.IsLiveLevelUpReturn = false;
        runtime.Core.CursorSave.PendingLiveLevelUpInterfaceRedraw = false;
        runtime.Modal.ModalCursor.ModalOpenCursorRegion = -1;
        RestorePendingPostLevelUpVitals();
        FlushDeferredPostLevelUpMinuteTail();
    }

    private void BeginSlowRestoreFadeIn()
    {
        var render = renderHelper.RenderHub;
        var preserveWaterCache = handoff.PreserveWaterCacheOnNextResume;
        handoff.PreserveWaterCacheOnNextResume = false;
        render.LightEngine.RebuildLightTableAfterSubscreen(!preserveWaterCache);
        render.ModernRenderer?.CommitPresentedSnapshot();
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
        runtime.Core.ModernHold.IsRawDrawPageFadeIn = false;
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
        var hasDeferredClickCursor = liveLevelUp && mc.ModalOpenCursorRegion >= 0 && mc.ModalOpenCursorPos.Y < LevelClassicHudRenderer.HudTopY;
        if (cs.SavedFadeCursorRegion >= 0) render.Input.RestoreCursorRegion(cs.SavedFadeCursorRegion);
        runtime.Buffers.WorldHudNoCursorPixels.AsSpan().CopyTo(framebuffer.Pixels);
        var applyPostSubscreenFog = cs.PendingPostSubscreenFogOverlay;
        cs.PendingPostSubscreenFogOverlay = false;
        if (applyPostSubscreenFog && render.Renderer3D.DeferFogOverlayToPostPhysics && render.LightEngine.IsFogOverlayActive)
        {
            render.LightEngine.ApplyFogOverlay(framebuffer, LevelClassic3DRenderer.ViewportHeight - 1);
            render.ModernRenderer?.MarkPresentedFogOverlayApplied();
            framebuffer.Pixels[..(LevelClassicHudRenderer.HudTopY * ClassicFramebuffer.Width)].CopyTo(runtime.Buffers.DrawPage.Pixels);
        }
        var skipHudBars = handoff.SkipHudBarsOnNextResume;
        handoff.SkipHudBarsOnNextResume = false;
        RestorePendingPostLevelUpVitals();
        FlushDeferredPostLevelUpMinuteTail();
        RestoreSubscreenHudAndOverlays(
            framebuffer, preservePortrait, wasRestPortraitFrozen, liveLevelUp,
            liveLevelUpInterfaceRedraw, skipHudBars, hasDeferredClickCursor);
        framebuffer.Pixels.CopyTo(runtime.Buffers.WorldHudNoCursorPixels);
    }

    private void RestoreSubscreenHudAndOverlays(
        ClassicFramebuffer framebuffer,
        bool preservePortrait,
        bool wasRestPortraitFrozen,
        bool liveLevelUp,
        bool liveLevelUpInterfaceRedraw,
        bool skipHudBars,
        bool hasDeferredClickCursor)
    {
        var render = renderHelper.RenderHub;
        ref var cs = ref runtime.Core.CursorSave;
        ref var mc = ref runtime.Modal.ModalCursor;

        if (!skipHudBars || wasRestPortraitFrozen || liveLevelUpInterfaceRedraw)
        {
            render.HudRenderer.DrawHudPanelAndBars(framebuffer);

            if (!preservePortrait || wasRestPortraitFrozen || liveLevelUpInterfaceRedraw)
                render.SkyRenderer.ResetWeatherDrops();
        }

        if (liveLevelUp)
        {
            renderHelper.RenderHudOverlaysWithoutWeapon(
                framebuffer, render.Input.CursorPosition, true, cs.SavedFadeCursorRegion, HudRenderOptions.OverlaysOnly);
            LevelPlayWorldLookup.ClearRow146(framebuffer);
        }
        else
        {
            RestoreNormalSubscreenOverlays(framebuffer, skipHudBars, cs.SavedFadeCursorRegion);
            sim.Motor.Messages.StepEffectMessageTimer();
        }

        if (hasDeferredClickCursor)
        {
            render.HudRenderer.DrawCursorOverlay(framebuffer, mc.ModalOpenCursorPos, mc.ModalOpenCursorRegion);
            mc.ModalOpenCursorRegion = -1;
        }
        else if (cs.SavedFadeCursorRegion >= 0)
            render.HudRenderer.DrawCursorOverlay(framebuffer, cs.SavedFadeCursorPos, cs.SavedFadeCursorRegion);
    }

    private void RestoreNormalSubscreenOverlays(ClassicFramebuffer framebuffer, bool skipHudBars, int savedCursorRegion)
    {
        var render = renderHelper.RenderHub;
        var viewShake = renderHelper.ResolvePresentViewShake();
        if (viewShake != 0 && (!skipHudBars || render.SkyRenderer.IsHurtShakeActive))
        {
            var bufs = runtime.Buffers;
            renderHelper.RenderHudOverlaysPreservingWeapon(
                bufs.DrawPage, render.Input.CursorPosition, true, savedCursorRegion, HudRenderOptions.OverlaysOnly);
            LevelPlayWorldLookup.ClearRow146(bufs.DrawPage);
            LevelPlayWorldLookup.ClearRow146(framebuffer);
            LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, viewShake);
            return;
        }
        renderHelper.RenderHudOverlaysPreservingWeapon(
            framebuffer, render.Input.CursorPosition, true, savedCursorRegion, HudRenderOptions.OverlaysOnly);
        LevelPlayWorldLookup.ClearRow146(framebuffer);
    }

    private void RestorePendingPostLevelUpVitals()
    {
        if (handoff.PendingPostLevelUpFatigueRestore is { } savedFatigue)
        {
            handoff.PendingPostLevelUpFatigueRestore = null;
            var maxFatigue = Math.Max(1, session.Player.Vitals.Derived.Tiers.MaxFatigue);
            session.Player.Vitals.Fatigue = Math.Clamp(savedFatigue, 0, maxFatigue);
        }

        if (handoff.PendingPostLevelUpSpRestore is { } savedSp)
        {
            handoff.PendingPostLevelUpSpRestore = null;
            session.Player.Vitals.Sp = Math.Clamp(savedSp, 0, session.Player.Vitals.MaxSp);
        }
    }

    private void FlushDeferredPostLevelUpMinuteTail()
    {
        var triggeredEnc = sim.ClockAndRest.FlushDeferredPostLevelUpFatigue(ambush =>
        {
            sim.Ai.StartQuestEncounter(ambush.Count, ambush.CreatureType, ambush.Level);
            sim.ClockAndRest.SetPendingAmbushMessage(LevelQuestAmbushText.ExpandAndWrap(session.Content, session, in ambush));
        });

        if (triggeredEnc is { IsQuestAmbush: false } enc)
            sim.Ai.StartQuestEncounter(enc.Count, enc.CreatureType, enc.Level);
    }
}
