namespace ArenaRE;

/// <summary>Restores gameplay state, ambush spawns, and wake-up modals when returning from Ria dreams or Jagar warnings.</summary>
[Level]
public class LevelPlayVisionReturnHandler(
    Log log,
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper,
    LevelPlayMessageBoxController messageBox,
    LevelPlayAudioController audioController,
    LevelPlayFieldRestOutcomes restOutcomes)
{
    /// <summary>Gets whether a dream or ambush vision return is queued to own the current level load.</summary>
    public bool HasPendingVisionReturn =>
        runtime.Modal.StoryState.PendingAfterDreamWakeMessage != null
        || (runtime.Modal.RestState.PendingTavernRestStepsRemaining > 0
            && runtime.Core.CursorSave.HasSavedSubscreenRestore);

    /// <summary>Checks for a queued dream or Jagar warning return; returns true when it owns the rest of <c>Load</c>.</summary>
    public bool TryHandlePendingVisionReturn()
    {
        ref var story = ref runtime.Modal.StoryState;

        if (story.PendingAfterDreamWakeMessage is not { } dreamWakeMsg)
        {
            if (runtime.Modal.RestState.PendingTavernRestStepsRemaining > 0
                && runtime.Core.CursorSave.HasSavedSubscreenRestore)
            {
                BeginTavernDreamReturn();
                return true;
            }

            return false;
        }

        story.PendingAfterDreamWakeMessage = null;
        var isJagarRestore = story.PendingAfterJagarWarningRestore;
        story.PendingAfterJagarWarningRestore = false;

        if (isJagarRestore && runtime.Core.CursorSave.HasSavedSubscreenRestore)
        {
            BeginJagarAmbushReturn(dreamWakeMsg);
            return true;
        }

        BeginDreamWakeReturn(dreamWakeMsg);
        return false;
    }

    private void BeginJagarAmbushReturn(string dreamWakeMsg)
    {
        ref var story = ref runtime.Modal.StoryState;

        if (story.PendingJagarEncounterTableRow >= 0)
        {
            var tableRow = story.PendingJagarEncounterTableRow;
            story.PendingJagarEncounterTableRow = -1;

            if (sim.ClockAndRest.CompleteDeferredJagarEncounter(tableRow) is { } jagarEnc && jagarEnc.Count > 0)
                sim.Ai.StartQuestEncounter(jagarEnc.Count, jagarEnc.CreatureType, jagarEnc.Level);
        }

        session.State.Carryover.Render.SubscreenRelocatedPlanes = true;
        renderHelper.RenderHub.LightEngine.RebuildLightTableAfterSubscreen(false);

        session.Clock.ResetPitTicksOnly();
        sim.ClockAndRest.CompleteDeferredJagarRestSlice(out var restCompleted, out var isCountdownDone);

        if (!restCompleted)
        {
            sim.Simulation.StepDeferredClockMinuteTick();
            sim.ClockAndRest.EndRest();
            sim.Ai.StepTick(0);
            sim.Magic.UpdateProjectiles();
        }

        audioController.UpdateDynamicMusic();
        RestoreJagarBackdropAndFade(restCompleted, isCountdownDone, dreamWakeMsg);
        log.Info($"Returned from Jagar warning vision in '{session.Geography.Location.LocationName}'.");
    }

    private void RestoreJagarBackdropAndFade(bool restCompleted, bool isCountdownDone, string dreamWakeMsg)
    {
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;
        runtime.Core.CursorSave.HasSavedSubscreenRestore = false;
        bufs.SavedSubscreenRestorePixels.AsSpan().CopyTo(framebuffer.Pixels);
        bufs.SavedSubscreenRestorePixels.AsSpan().CopyTo(bufs.WorldHudNoCursorPixels);
        session.State.Carryover.Render.SubscreenRelocatedPlanes = true;
        renderHelper.RenderHub.LightEngine.RebuildLightTableAfterSubscreen(false);
        renderHelper.RenderHub.ModernRenderer?.CommitPresentedSnapshot();

        if (!renderHelper.MenuHost.IsModernUiActive)
            runtime.Core.ModernHold.HoldOpaqueVramUntilNextTick = true;

        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;
        framebuffer.SetPaletteRgb6(bufs.DrawPage.PaletteRgb6);

        var restMsgs = renderHelper.Content.Catalog.Tables.Domains.LevelSim.RestAndVision.RestMessages;
        var doneMsg = isCountdownDone ? restMsgs.Done : restMsgs.Rested;
        Action openModal = restCompleted
            ? () => restOutcomes.OpenJagarCompletedWakeModal(doneMsg)
            : () => OpenJagarEnemiesModal(dreamWakeMsg);

        if (renderHelper.MenuHost.IsModernUiActive)
        {
            openModal();
            return;
        }

        bufs.Fade.StartFadeIn(
            ClassicPaletteFade.DefaultFadeInSteps,
            ClassicPaletteFade.FastFadeRetraces,
            onComplete: () =>
            {
                if (restCompleted && isCountdownDone)
                    bufs.Fade.StartFullHold(10, openModal);
                else openModal();
            });
    }

    private void OpenJagarEnemiesModal(string dreamWakeMsg)
    {
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;
        CaptureJagarDissolveSource(framebuffer, bufs);
        var suppressCursorOnDismiss = RenderJagarCleanWorldFrame(framebuffer, bufs);

        ref var df = ref runtime.Modal.DissolveFlags;
        df.ModalDrawHudOnDismiss = true;
        df.ModalSuppressCursorOnDismiss = suppressCursorOnDismiss;
        messageBox.OpenMessageBox(
            dreamWakeMsg,
            PlayMessageBoxOptions.FontA(
                runtime.Core.CursorSave.ActiveClipBottom,
                () =>
                {
                    runtime.Core.CursorSave.ActiveClipBottom = ClassicFramebuffer.Height;
                    runtime.Core.CursorFrame.LastTickSuppressViewportCursor = suppressCursorOnDismiss;

                    if (!suppressCursorOnDismiss)
                        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = false;

                    sim.Motor.Messages.StepHudMessageTimer();
                    sim.Motor.Messages.StepEffectMessageTimer();
                    session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame);
                }));
    }

    private void CaptureJagarDissolveSource(ClassicFramebuffer framebuffer, LevelPlayBuffers bufs)
    {
        var render = renderHelper.RenderHub;
        bufs.SavedSubscreenRestorePixels.AsSpan().CopyTo(framebuffer.Pixels);
        framebuffer.SetPaletteRgb6(bufs.DrawPage.PaletteRgb6);

        if (runtime.Core.CursorSave.SavedFadeCursorRegion >= 0)
            render.Input.RestoreCursorRegion(runtime.Core.CursorSave.SavedFadeCursorRegion);

        var camTile = new Vec2i(sim.Motor.CameraPosition.X >> 7, sim.Motor.CameraPosition.Y >> 7);
        render.HudRenderer.DrawHudMessage(framebuffer);
        sim.Motor.Messages.StepHudMessageTimer();
        render.HudRenderer.DrawEffectMessage(framebuffer, camTile);
        sim.Motor.Messages.StepEffectMessageTimer();
        var suppressViewportCursor = runtime.Modal.StoryState.PendingJagarSuppressViewportCursor;
        runtime.Modal.StoryState.PendingJagarSuppressViewportCursor = false;
        if (!suppressViewportCursor)
            render.HudRenderer.DrawCursorOverlay(framebuffer, render.Input.CursorPosition, render.Input.ActiveCursorRegion);
        LevelPlayWorldLookup.ClearRow146(framebuffer);
        render.HudRenderer.DrawStatusBars(framebuffer);
        framebuffer.Pixels.CopyTo(bufs.ModalDissolveFromPixels);
        runtime.Modal.DissolveFlags.ModalHasPreSavedVram = true;
    }

    private bool RenderJagarCleanWorldFrame(ClassicFramebuffer framebuffer, LevelPlayBuffers bufs)
    {
        var render = renderHelper.RenderHub;
        bufs.SavedJagarCleanBackdropPixels.AsSpan().CopyTo(framebuffer.Pixels);
        render.HudRenderer.DrawStatusBars(framebuffer);
        var r3d = render.Renderer3D;
        restOutcomes.SyncSkyAndDrawPagePalette();
        r3d.DosFrameCounter = Math.Max(0, sim.Ai.FrameCounter - 1);
        r3d.SuppressLiveCreatures = true;
        render.ModernRenderer?.CapturePreDrawEntSnapshots();
        r3d.RenderWorld(bufs.DrawPage);
        r3d.SuppressLiveCreatures = false;
        render.ModernRenderer?.CapturePreTickSnapshot();
        var suppressCursorOnDismiss = sim.Motor.IsFalling || sim.Motor.IsJumping;
        sim.Motor.UpdateVerticalPhysics();
        if (r3d.DeferFogOverlayToPostPhysics && render.LightEngine.IsFogOverlayActive)
            render.LightEngine.ApplyFogOverlay(bufs.DrawPage, LevelClassic3DRenderer.ViewportHeight - 1);

        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, renderHelper.ResolvePresentViewShake());
        render.ModernRenderer?.CommitPresentedSnapshot();
        runtime.Core.ModernHold.HoldOpaqueVramUntilNextTick = false;
        render.LightEngine.UpdatePlayerLightRadius();
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        bufs.Fade.Reset();
        return suppressCursorOnDismiss;
    }

    private void BeginTavernDreamReturn()
    {
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;
        runtime.Core.CursorSave.HasSavedSubscreenRestore = false;
        renderHelper.RenderHub.SkyRenderer.ResetWeatherDrops();

        if (renderHelper.MenuHost.IsModernUiActive)
        {
            framebuffer.SetPaletteRgb6(bufs.DrawPage.PaletteRgb6);
            bufs.Fade.Reset();
            runtime.Core.CursorFrame.HasRenderedWorldFrame = false;
            runtime.Core.CursorFrame.SuppressCursorUntilNextTick = false;
            return;
        }

        bufs.SavedSubscreenRestorePixels.AsSpan().CopyTo(framebuffer.Pixels);
        bufs.SavedSubscreenRestorePixels.AsSpan().CopyTo(bufs.WorldHudNoCursorPixels);
        session.State.Carryover.Render.SubscreenRelocatedPlanes = true;
        renderHelper.RenderHub.LightEngine.RebuildLightTableAfterSubscreen(false);
        renderHelper.RenderHub.ModernRenderer?.CommitPresentedSnapshot();
        runtime.Core.ModernHold.HoldOpaqueVramUntilNextTick = true;
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;

        if (renderHelper.MenuHost.Assets.WorldPalette != null)
            framebuffer.SetPalette(renderHelper.MenuHost.Assets.WorldPalette);

        bufs.Fade.StartFadeIn(
            steps: 1,
            retracesPerStep: ClassicPaletteFade.FastFadeRetraces,
            onComplete: () =>
            {
                framebuffer.SetPaletteRgb6(bufs.DrawPage.PaletteRgb6);
                bufs.Fade.Reset();
            });
    }

    private void BeginDreamWakeReturn(string dreamWakeMsg)
    {
        var hasSavedRestore = runtime.Core.CursorSave.HasSavedSubscreenRestore;
        runtime.Core.CursorSave.HasSavedSubscreenRestore = false;

        var renderCarry = session.State.Carryover.Render;
        renderCarry.SubscreenRelocatedPlanes = true;
        renderCarry.WaterBackdropCached = false;
        renderCarry.WaterFrame0OverflowOverlay = null;
        var skyLight = renderHelper.RenderHub.LightEngine.SkyLightLevel;
        renderCarry.CachedWaterShadeRow = hasSavedRestore
            && sim.Grid.Meta.IsOutdoorSky
            && skyLight != LevelLightConstants.FullDayLightLevel
            ? skyLight >> 8
            : 0;

        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;
        var render = renderHelper.RenderHub;

        if (hasSavedRestore)
            bufs.SavedSubscreenRestorePixels.AsSpan().CopyTo(framebuffer.Pixels);
        else framebuffer.Clear(0);

        var lampOff = LevelSkyConstants.StreetLampPaletteIndex * 3;
        var savedLampR = framebuffer.PaletteRgb6[lampOff];
        var savedLampG = framebuffer.PaletteRgb6[lampOff + 1];
        var savedLampB = framebuffer.PaletteRgb6[lampOff + 2];

        render.LightEngine.RebuildLightTableAfterSubscreen(false);
        render.LightEngine.ApplyDreamReturnSkyStep(framebuffer);
        render.SkyRenderer.UpdateSkyColors(framebuffer);
        render.SkyRenderer.UpdateOutdoorLight(framebuffer);
        framebuffer.SetPaletteEntryRgb6(LevelSkyConstants.StreetLampPaletteIndex, savedLampR, savedLampG, savedLampB);
        bufs.DrawPage.SetPaletteRgb6(framebuffer.PaletteRgb6);
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = hasSavedRestore;

        if (!renderHelper.MenuHost.IsModernUiActive)
            runtime.Core.ModernHold.HoldOpaqueVramUntilNextTick = true;

        if (renderHelper.MenuHost.Assets.WorldPalette != null)
            framebuffer.SetPalette(renderHelper.MenuHost.Assets.WorldPalette);

        if (renderHelper.MenuHost.IsModernUiActive)
        {
            OpenDreamWakeModal(dreamWakeMsg, hasSavedRestore);
            return;
        }

        bufs.Fade.StartFadeIn(
            steps: 1,
            retracesPerStep: ClassicPaletteFade.FastFadeRetraces,
            onComplete: () => OpenDreamWakeModal(dreamWakeMsg, hasSavedRestore));
    }

    private void OpenDreamWakeModal(string dreamWakeMsg, bool hasSavedRestore)
    {
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;
        bufs.WorldHudNoCursorPixels.AsSpan().CopyTo(framebuffer.Pixels);
        framebuffer.SetPaletteRgb6(bufs.DrawPage.PaletteRgb6);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.ModernHold.HoldOpaqueVramUntilNextTick = false;
        runtime.Core.ModernHold.HoldOpaqueVramDuringModal = !renderHelper.MenuHost.IsModernUiActive && hasSavedRestore;
        bufs.Fade.Reset();
        messageBox.OpenMessageBox(
            dreamWakeMsg,
            PlayMessageBoxOptions.FontA(ClassicFramebuffer.Height, () => CompleteDreamWakeDismiss(hasSavedRestore)));
    }

    private void CompleteDreamWakeDismiss(bool hasSavedRestore)
    {
        var framebuffer = renderHelper.MenuHost.Screen;
        var render = renderHelper.RenderHub;
        runtime.Modal.RestState.ActiveRestBannerText = null;
        runtime.Core.ModernHold.HoldOpaqueVramDuringModal = false;
        runtime.Core.CursorSave.ActiveClipBottom = ClassicFramebuffer.Height;

        if (!sim.Doors.HasPendingTransition)
            sim.Ai.TickTownsfolkReturn(false);

        restOutcomes.SyncSkyAndDrawPagePalette();
        sim.Simulation.StepDeferredClockMinuteTick();
        if (render.Renderer3D.DeferFogOverlayToPostPhysics && render.LightEngine.IsFogOverlayActive)
            render.LightEngine.ApplyFogOverlay(runtime.Buffers.DrawPage, LevelClassic3DRenderer.ViewportHeight - 1);
        var viewportBlank = !renderHelper.MenuHost.IsModernUiActive
            && framebuffer.Pixels[..(LevelClassicHudRenderer.HudTopY * ClassicFramebuffer.Width)].IndexOfAnyExcept((byte)0) < 0;
        if (viewportBlank)
            runtime.Core.ModernHold.HoldBlankViewportWithOverlaysUntilNextTick = true;
        render.HudRenderer.DrawHudPanelAndBars(framebuffer);
        render.SkyRenderer.ResetWeatherDrops();
        renderHelper.RenderHudOverlaysPreservingWeapon(
            framebuffer, render.Input.CursorPosition, true, -1, HudRenderOptions.OverlaysOnly);
        LevelPlayWorldLookup.ClearRow146(framebuffer);
        framebuffer.Pixels.CopyTo(runtime.Buffers.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = false;
        var region = runtime.Core.CursorSave.SavedFadeCursorRegion >= 0
            ? runtime.Core.CursorSave.SavedFadeCursorRegion
            : 4;
        render.Input.RestoreCursorRegion(region);

        if (hasSavedRestore)
            session.Clock.AdvanceBiosTicks(LevelSimulation.PitTicksPerGameFrame);
        else session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame);
    }
}
