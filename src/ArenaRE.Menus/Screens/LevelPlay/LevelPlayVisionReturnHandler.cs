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
    LevelPlayAudioController audioController)
{
    /// <summary>Checks for a queued dream or Jagar warning return; returns true when it owns the rest of <c>Load</c>.</summary>
    public bool TryHandlePendingVisionReturn()
    {
        ref var story = ref runtime.Modal.StoryState;

        if (story.PendingAfterDreamWakeMessage is not { } dreamWakeMsg)
            return false;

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

        session.Clock.SetPitTicks(0, 0);
        sim.Ai.StepTick(0);
        audioController.UpdateDynamicMusic();

        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;
        runtime.Core.CursorSave.HasSavedSubscreenRestore = false;
        bufs.SavedSubscreenRestorePixels.AsSpan().CopyTo(framebuffer.Pixels);
        bufs.SavedSubscreenRestorePixels.AsSpan().CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        renderHelper.RenderHub.SkyRenderer.UpdateSkyColors(framebuffer);
        renderHelper.RenderHub.SkyRenderer.UpdateOutdoorLight(framebuffer);
        bufs.DrawPage.SetPaletteRgb6(framebuffer.PaletteRgb6);

        if (renderHelper.MenuHost.Assets.WorldPalette != null)
            framebuffer.SetPalette(renderHelper.MenuHost.Assets.WorldPalette);

        bufs.Fade.StartFadeIn(
            ClassicPaletteFade.DefaultFadeInSteps,
            ClassicPaletteFade.FastFadeRetraces,
            onComplete: () => OpenJagarEnemiesModal(dreamWakeMsg));
        log.Info($"Returned from Jagar warning vision in '{session.Geography.Location.LocationName}'.");
    }

    private void OpenJagarEnemiesModal(string dreamWakeMsg)
    {
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;
        var render = renderHelper.RenderHub;
        bufs.SavedSubscreenRestorePixels.AsSpan().CopyTo(framebuffer.Pixels);
        framebuffer.SetPaletteRgb6(bufs.DrawPage.PaletteRgb6);

        if (runtime.Core.CursorSave.SavedFadeCursorRegion >= 0)
            render.Input.RestoreCursorRegion(runtime.Core.CursorSave.SavedFadeCursorRegion);

        render.HudRenderer.DrawCursorOverlay(framebuffer, render.Input.CursorPosition, render.Input.ActiveCursorRegion);
        framebuffer.Pixels.CopyTo(bufs.ModalDissolveFromPixels);
        ref var df = ref runtime.Modal.DissolveFlags;
        df.ModalHasPreSavedVram = true;

        bufs.SavedJagarCleanBackdropPixels.AsSpan().CopyTo(framebuffer.Pixels);
        bufs.SavedJagarCleanBackdropPixels.AsSpan().CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        bufs.Fade.Reset();
        df.ModalDrawHudOnDismiss = true;
        messageBox.OpenMessageBox(
            dreamWakeMsg,
            PlayMessageBoxOptions.FontA(
                ClassicFramebuffer.Height,
                () =>
                {
                    runtime.Core.CursorSave.ActiveClipBottom = ClassicFramebuffer.Height;
                    session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame);
                }));
    }

    private void BeginDreamWakeReturn(string dreamWakeMsg)
    {
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;
        var render = renderHelper.RenderHub;
        framebuffer.Clear(0);
        render.SkyRenderer.UpdateSkyColors(framebuffer);
        render.SkyRenderer.UpdateOutdoorLight(framebuffer);
        bufs.DrawPage.SetPaletteRgb6(framebuffer.PaletteRgb6);
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;

        if (renderHelper.MenuHost.Assets.WorldPalette != null)
            framebuffer.SetPalette(renderHelper.MenuHost.Assets.WorldPalette);

        bufs.Fade.StartFadeIn(
            steps: 1,
            retracesPerStep: ClassicPaletteFade.FastFadeRetraces,
            onComplete: () => OpenDreamWakeModal(dreamWakeMsg));
    }

    private void OpenDreamWakeModal(string dreamWakeMsg)
    {
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;
        framebuffer.Clear(0);
        framebuffer.SetPaletteRgb6(bufs.DrawPage.PaletteRgb6);
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        bufs.Fade.Reset();
        messageBox.OpenMessageBox(
            dreamWakeMsg,
            PlayMessageBoxOptions.FontA(ClassicFramebuffer.Height, CompleteDreamWakeDismiss));
    }

    private void CompleteDreamWakeDismiss()
    {
        var framebuffer = renderHelper.MenuHost.Screen;
        var render = renderHelper.RenderHub;
        sim.Simulation.StepDeferredClockMinuteTick();
        render.HudRenderer.DrawHudPanelAndBars(framebuffer);
        renderHelper.RenderHudOverlaysPreservingWeapon(
            framebuffer,
            render.Input.CursorPosition,
            true,
            -1,
            HudRenderOptions.OverlaysOnly);
        framebuffer.Pixels.CopyTo(runtime.Buffers.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = false;
        var region = runtime.Core.CursorSave.SavedFadeCursorRegion >= 0
            ? runtime.Core.CursorSave.SavedFadeCursorRegion
            : 4;
        render.Input.RestoreCursorRegion(region);
        session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame);
    }
}
