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

        if (renderHelper.MenuHost.IsModernUiActive)
        {
            OpenJagarEnemiesModal(dreamWakeMsg);
        }
        else
        {
            bufs.Fade.StartFadeIn(
                ClassicPaletteFade.DefaultFadeInSteps,
                ClassicPaletteFade.FastFadeRetraces,
                onComplete: () => OpenJagarEnemiesModal(dreamWakeMsg));
        }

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

        var camTile = new Vec2i(sim.Motor.CameraPosition.X >> 7, sim.Motor.CameraPosition.Y >> 7);
        render.HudRenderer.DrawEffectMessage(framebuffer, camTile);
        sim.Motor.Messages.StepEffectMessageTimer();
        render.HudRenderer.DrawCursorOverlay(framebuffer, render.Input.CursorPosition, render.Input.ActiveCursorRegion);
        framebuffer.Pixels.CopyTo(bufs.ModalDissolveFromPixels);
        ref var df = ref runtime.Modal.DissolveFlags;
        df.ModalHasPreSavedVram = true;

        bufs.SavedJagarCleanBackdropPixels.AsSpan().CopyTo(framebuffer.Pixels);
        var r3d = render.Renderer3D;
        bufs.DrawPage.SetPaletteRgb6(framebuffer.PaletteRgb6);
        r3d.DosFrameCounter = Math.Max(0, sim.Ai.FrameCounter - 1);
        r3d.SuppressLiveCreatures = true;
        r3d.RenderWorld(bufs.DrawPage);
        r3d.SuppressLiveCreatures = false;
        var suppressCursorOnDismiss = sim.Motor.IsFalling || sim.Motor.IsJumping;
        sim.Motor.UpdateVerticalPhysics();

        if (r3d.DeferFogOverlayToPostPhysics && render.LightEngine.IsFogOverlayActive)
            render.LightEngine.ApplyFogOverlay(bufs.DrawPage, LevelClassic3DRenderer.ViewportHeight - 1);

        LevelPlayWorldLookup.ClearRow146(bufs.DrawPage);
        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, renderHelper.ResolvePresentViewShake());
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        bufs.Fade.Reset();
        df.ModalDrawHudOnDismiss = true;
        df.ModalSuppressCursorOnDismiss = suppressCursorOnDismiss;
        messageBox.OpenMessageBox(
            dreamWakeMsg,
            PlayMessageBoxOptions.FontA(
                ClassicFramebuffer.Height,
                () =>
                {
                    runtime.Core.CursorSave.ActiveClipBottom = ClassicFramebuffer.Height;
                    sim.Motor.Messages.StepEffectMessageTimer();
                    session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame);
                }));
    }

    private void BeginDreamWakeReturn(string dreamWakeMsg)
    {
        var renderCarry = session.State.Carryover.Render;
        renderCarry.WaterBackdropCached = false;
        renderCarry.WaterFrame0OverflowOverlay = null;
        renderCarry.CachedWaterShadeRow = 0;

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

        if (renderHelper.MenuHost.IsModernUiActive)
        {
            OpenDreamWakeModal(dreamWakeMsg);
            return;
        }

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
        runtime.Core.CursorSave.ActiveClipBottom = ClassicFramebuffer.Height;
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
