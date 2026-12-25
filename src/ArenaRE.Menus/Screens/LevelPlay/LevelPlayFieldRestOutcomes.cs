namespace ArenaRE;

/// <summary>Handles field-rest quest ambushes, Jagar warning visions, Ria dreams, and wake-up completion modals.</summary>
[Level]
public class LevelPlayFieldRestOutcomes(
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper,
    LevelPlayMessageBoxController messageBox,
    LevelPlayAudioController audioController,
    LevelPlayTransitionController transitions,
    LevelPlayLevelUpController levelUp)
{
    /// <summary>Updates outdoor lighting and sky colors and copies the active palette to the offscreen draw page.</summary>
    public void SyncSkyAndDrawPagePalette()
    {
        var framebuffer = renderHelper.MenuHost.Screen;
        var lightEngine = renderHelper.RenderHub.LightEngine;
        var sky = renderHelper.RenderHub.SkyRenderer;
        lightEngine.UpdateOutdoorLight(framebuffer);

        if (lightEngine.NeedsSkyObjectRebuild)
        {
            sky.RebuildSkyObjects();
            lightEngine.AcknowledgeSkyObjectRebuild();
        }

        if (lightEngine.NeedsWaterRelight)
            lightEngine.AcknowledgeWaterRelight();

        sky.UpdateSkyColors(framebuffer);
        sky.UpdateOutdoorLight(framebuffer);
        runtime.Buffers.DrawPage.SetPaletteRgb6(framebuffer.PaletteRgb6);
    }

    /// <summary>Draws the unsheathed first-person weapon sprite onto <paramref name="drawPage"/> without advancing animation.</summary>
    public void DrawRestWeaponIfDrawn(ClassicFramebuffer drawPage)
    {
        if (sim.Motor.IsWeaponDrawn)
            renderHelper.RenderHub.HudRenderer.DrawFirstPersonWeaponReadOnly(drawPage);
    }

    /// <summary>Applies the deferred outdoor fog overlay to <paramref name="drawPage"/> when active.</summary>
    public bool ApplyDeferredFogOverlayIfActive(ClassicFramebuffer drawPage)
    {
        var render = renderHelper.RenderHub;

        if (!render.Renderer3D.DeferFogOverlayToPostPhysics
            || !render.LightEngine.IsFogOverlayActive
            || !render.LightEngine.ApplyFogOverlay(drawPage, LevelClassic3DRenderer.ViewportHeight - 1))
        {
            return false;
        }

        render.ModernRenderer?.MarkPresentedFogOverlayApplied();
        return true;
    }

    /// <summary>Presents a quest-ambush message box that interrupted a live field-rest slice.</summary>
    public void OpenFieldRestQuestAmbushModal(
        ClassicFramebuffer framebuffer,
        LevelPlayBuffers bufs,
        string bannerText,
        string ambushText)
    {
        framebuffer.Pixels.CopyTo(bufs.ModalDissolveFromPixels);
        SyncSkyAndDrawPagePalette();
        runtime.Modal.RestState.ActiveRestBannerText = bannerText;
        DrawRestWeaponIfDrawn(bufs.DrawPage);
        renderHelper.RenderHub.HudRenderer.DrawHeldKeys(bufs.DrawPage);
        renderHelper.RenderHub.HudRenderer.DrawPartyFaces(bufs.DrawPage);
        renderHelper.RenderHub.HudRenderer.DrawRestBanner(bufs.DrawPage, bannerText);
        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, renderHelper.ResolvePresentViewShake());
        renderHelper.RenderHub.ModernRenderer?.CommitPresentedSnapshot();
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;

        ref var df = ref runtime.Modal.DissolveFlags;
        df.ModalHasPreSavedVram = true;
        df.ModalDrawHudOnDismiss = true;
        messageBox.OpenMessageBox(
            ambushText,
            new(
                QuestRules.DefaultQuestTextColor,
                LevelClassicHudRenderer.HudTopY,
                5,
                CompleteFieldRestAmbushDismiss,
                true,
                PlayMessageFont.Arena,
                null,
                false));
        DrainAndUpdateAudio();
    }

    /// <summary>Resolves death, Ria dream vision, completion modal, or ongoing rest tail after a field-rest slice.</summary>
    public bool FinishFieldRestSliceOutcome(RestHoursResult res, bool isCountdown, ClassicFramebuffer framebuffer)
    {
        if (res.InterruptedByDeath)
        {
            session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame);
            audioController.DrainLevelSounds();
            return true;
        }

        if (res.TriggerRiaDream)
        {
            BeginFieldRestDreamVision(res, isCountdown);
            return false;
        }

        if (!sim.ClockAndRest.IsResting)
        {
            ScheduleFieldRestCompletionModal(isCountdown);
            return false;
        }

        if (!(sim.Motor.IsFalling || sim.Motor.IsJumping))
        {
            var input = renderHelper.RenderHub.Input;
            renderHelper.RenderHub.HudRenderer.DrawCursorOverlay(framebuffer, input.CursorPosition, input.ActiveCursorRegion);
        }

        sim.Simulation.StepDeferredClockMinuteTick();
        session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame);
        DrainAndUpdateAudio();
        return false;
    }

    /// <summary>Snapshots clean and bannered rest buffers and fades into a Jagar ambush warning vision.</summary>
    public void BeginJagarAmbushVision(string bannerText, int jagarTextId, int jagarTableRow)
    {
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;
        var shake = renderHelper.ResolvePresentViewShake();
        var savedVga = framebuffer.Pixels.ToArray();
        var hudStart = LevelClassicHudRenderer.HudTopY * ClassicFramebuffer.Width;
        framebuffer.Pixels[hudStart..].CopyTo(bufs.WorldHudNoCursorPixels.AsSpan(hudStart));
        bufs.DrawPage.SetPaletteRgb6(framebuffer.PaletteRgb6);
        bufs.WorldHudNoCursorPixels.AsSpan().CopyTo(framebuffer.Pixels);
        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, shake);
        framebuffer.Pixels.CopyTo(bufs.SavedJagarCleanBackdropPixels);
        renderHelper.RenderHub.HudRenderer.DrawHeldKeys(bufs.DrawPage);
        renderHelper.RenderHub.HudRenderer.DrawPartyFaces(bufs.DrawPage);
        renderHelper.RenderHub.HudRenderer.DrawRestBanner(bufs.DrawPage, bannerText);
        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, shake);
        framebuffer.Pixels.CopyTo(bufs.SavedSubscreenRestorePixels);
        savedVga.AsSpan().CopyTo(framebuffer.Pixels);
        runtime.Core.CursorSave.HasSavedSubscreenRestore = true;
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        var suppressViewportCursor = runtime.Core.CursorFrame.LastTickSuppressViewportCursor;
        RestorePreviousTickCursorSuppression();
        ref var story = ref runtime.Modal.StoryState;
        story.PendingAfterDreamWakeMessage =
            renderHelper.Content.Catalog.Tables.Domains.LevelSim.RestAndVision.RestMessages.EnemiesInterrupted;
        story.PendingAfterJagarWarningRestore = true;
        story.PendingJagarEncounterTableRow = jagarTableRow;
        story.PendingJagarSuppressViewportCursor = suppressViewportCursor;

        var warningIdx = Math.Max(0, jagarTextId - VisionCatalog.FirstJagarWarningTemplateId);
        var jagarReq = VisionRequest.CreateJagarWarning(warningIdx);
        audioController.DrainLevelSounds();
        transitions.StartVisionFade(
            jagarReq, ClassicPaletteFade.ReadPaletteLeadRetraces,
            ClassicPaletteFade.DefaultFadeOutSteps, ClassicPaletteFade.FastFadeRetraces);
    }

    private void CompleteFieldRestAmbushDismiss()
    {
        sim.ClockAndRest.CancelRestKeepSubStep();
        renderHelper.RenderHub.HudRenderer.FreezePortraitRecovery = false;
        session.Player.Hud.HudPortraitDirty = true;
        runtime.Core.CursorSave.ActiveClipBottom = ClassicFramebuffer.Height;
        runtime.Modal.RestState.ActiveRestBannerText = null;
        sim.Simulation.StepDeferredClockMinuteTick();
        session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame);
    }

    private void BeginFieldRestDreamVision(RestHoursResult res, bool isCountdown)
    {
        var bufs = runtime.Buffers;

        if (res.Dream.FirstDreamTextId <= 0)
        {
            bufs.WorldHudNoCursorPixels.AsSpan().CopyTo(bufs.SavedSubscreenRestorePixels);
            var viewportBytes = LevelClassicHudRenderer.HudTopY * ClassicFramebuffer.Width;
            bufs.DrawPage.Pixels[..viewportBytes].CopyTo(bufs.SavedSubscreenRestorePixels.AsSpan(0, viewportBytes));
            runtime.Core.CursorSave.HasSavedSubscreenRestore = true;
        }
        else runtime.Core.CursorSave.HasSavedSubscreenRestore = false;

        RestorePreviousTickCursorSuppression();
        var input = renderHelper.RenderHub.Input;

        if (!runtime.Core.CursorFrame.SuppressCursorUntilNextTick
            && !runtime.Core.CursorFrame.LastTickSuppressViewportCursor)
        {
            renderHelper.RenderHub.HudRenderer.DrawCursorOverlay(
                renderHelper.MenuHost.Screen, input.CursorPosition, input.ActiveCursorRegion);
        }

        var restMsgs = renderHelper.Content.Catalog.Tables.Domains.LevelSim.RestAndVision.RestMessages;
        runtime.Modal.StoryState.PendingAfterDreamWakeMessage = isCountdown ? restMsgs.Done : restMsgs.Rested;
        var visionRequest = VisionRequest.FromRestDream(res);
        audioController.DrainLevelSounds();
        transitions.StartVisionFade(
            visionRequest, 10 + ClassicPaletteFade.ReadPaletteLeadRetraces,
            ClassicPaletteFade.DefaultFadeOutSteps, ClassicPaletteFade.FastFadeRetraces);
    }

    private void ScheduleFieldRestCompletionModal(bool isCountdown)
    {
        var finalTickSuppressViewportCursor = runtime.Core.CursorFrame.LastTickSuppressViewportCursor;
        RestorePreviousTickCursorSuppression();
        var framebuffer = renderHelper.MenuHost.Screen;
        var input = renderHelper.RenderHub.Input;

        if (!runtime.Core.CursorFrame.SuppressCursorUntilNextTick
            && !runtime.Core.CursorFrame.LastTickSuppressViewportCursor)
        {
            renderHelper.RenderHub.HudRenderer.DrawCursorOverlay(framebuffer, input.CursorPosition, input.ActiveCursorRegion);
        }

        var restMsgs = renderHelper.Content.Catalog.Tables.Domains.LevelSim.RestAndVision.RestMessages;
        var doneMsg = isCountdown ? restMsgs.Done : restMsgs.Rested;
        runtime.Core.CursorSave.SavedFadeCursorRegion = input.ActiveCursorRegion;
        runtime.Core.CursorSave.SavedFadeCursorPos = input.CursorPosition;

        if (renderHelper.MenuHost.IsModernUiActive || !isCountdown)
            OpenFieldRestCompletionModal(doneMsg, finalTickSuppressViewportCursor);
        else runtime.Buffers.Fade.StartFullHold(10, () => OpenFieldRestCompletionModal(doneMsg, finalTickSuppressViewportCursor));

        DrainAndUpdateAudio();
    }

    private void OpenFieldRestCompletionModal(string doneMsg, bool suppressViewportCursorOnDismiss)
    {
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;
        framebuffer.Pixels.CopyTo(bufs.ModalDissolveFromPixels);
        ref var df = ref runtime.Modal.DissolveFlags;
        df.ModalHasPreSavedVram = true;
        bufs.WorldHudNoCursorPixels.AsSpan().CopyTo(framebuffer.Pixels);
        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, renderHelper.ResolvePresentViewShake());
        renderHelper.RenderHub.ModernRenderer?.CommitPresentedSnapshot();

        if (session.Player.Vitals.Hp <= session.Player.Vitals.MaxHp / 10)
        {
            runtime.Core.CursorSave.ActiveClipBottom = ClassicFramebuffer.Height;
            renderHelper.RenderHub.HudRenderer.DrawHudPanelAndBars(framebuffer);
            renderHelper.RenderHub.SkyRenderer.ResetWeatherDrops();
        }

        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        var modalClipBottom = runtime.Core.CursorSave.ActiveClipBottom;
        df.ModalDrawHudOnDismiss = false;
        messageBox.OpenMessageBox(
            doneMsg,
            PlayMessageBoxOptions.FontA(
                modalClipBottom,
                () => CompleteFieldRestDismiss(false, suppressViewportCursorOnDismiss)));
    }

    /// <summary>Opens the wake-up completion box after a Jagar warning vision finished the final rest hour.</summary>
    public void OpenJagarCompletedWakeModal(string doneMsg)
    {
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;
        runtime.Core.ModernHold.HoldOpaqueVramUntilNextTick = false;
        bufs.Fade.Reset();
        framebuffer.Pixels.CopyTo(bufs.ModalDissolveFromPixels);
        ref var df = ref runtime.Modal.DissolveFlags;
        df.ModalHasPreSavedVram = true;
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        df.ModalDrawHudOnDismiss = false;
        var suppressViewportCursor = runtime.Modal.StoryState.PendingJagarSuppressViewportCursor;
        runtime.Modal.StoryState.PendingJagarSuppressViewportCursor = false;
        var modalClipBottom = runtime.Core.CursorSave.ActiveClipBottom;
        messageBox.OpenMessageBox(
            doneMsg,
            PlayMessageBoxOptions.FontA(
                modalClipBottom,
                () => CompleteFieldRestDismiss(true, suppressViewportCursor)));
    }

    private void CompleteFieldRestDismiss(bool fromJagarVision, bool suppressViewportCursorOnDismiss)
    {
        runtime.Modal.RestState.ActiveRestBannerText = null;
        runtime.Core.CursorSave.ActiveClipBottom = ClassicFramebuffer.Height;
        if (!sim.Doors.HasPendingTransition)
            sim.Ai.TickTownsfolkReturn(false);
        SyncSkyAndDrawPagePalette();
        if (ApplyDeferredFogOverlayIfActive(runtime.Buffers.DrawPage))
            LevelClassic3DRenderer.PresentViewWithShake(
                runtime.Buffers.DrawPage, renderHelper.MenuHost.Screen, renderHelper.ResolvePresentViewShake());
        if (session.Clock.HasElapsedMinute
            && sim.ClockAndRest.RunLevelUpCheck(out var levelsGained, out _, out _, deferBonusRoll: true))
        {
            audioController.DrainLevelSounds();
            levelUp.OpenLevelUpNoticeModal(0, true, true, levelsGained);
            return;
        }
        RestoreHudAfterFieldRestDismiss(fromJagarVision, suppressViewportCursorOnDismiss);
    }

    private void RestoreHudAfterFieldRestDismiss(bool fromJagarVision, bool suppressViewportCursorOnDismiss)
    {
        var hud = renderHelper.RenderHub.HudRenderer;
        var framebuffer = renderHelper.MenuHost.Screen;
        hud.FreezePortraitRecovery = false;
        session.Player.Hud.HudPortraitDirty = true;
        hud.DrawHudPanelAndBars(framebuffer);
        renderHelper.RenderHub.SkyRenderer.ResetWeatherDrops();
        renderHelper.RenderHudOverlaysPreservingWeapon(
            framebuffer, renderHelper.RenderHub.Input.CursorPosition, true,
            runtime.Core.CursorSave.SavedFadeCursorRegion, HudRenderOptions.OverlaysOnly);
        LevelPlayWorldLookup.ClearRow146(framebuffer);
        framebuffer.Pixels.CopyTo(runtime.Buffers.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.LastTickSuppressViewportCursor = suppressViewportCursorOnDismiss;
        var camTile = new Vec2i(sim.Motor.CameraPosition.X >> 7, sim.Motor.CameraPosition.Y >> 7);
        sim.Motor.Messages.StepTimers(camTile);
        var hadElapsedMinute = session.Clock.HasElapsedMinute;
        sim.Simulation.StepDeferredClockMinuteTick();

        if (hadElapsedMinute)
        {
            hud.DrawStatusBars(framebuffer);
            framebuffer.Pixels.CopyTo(runtime.Buffers.WorldHudNoCursorPixels);
        }

        if (fromJagarVision)
            session.Clock.AdvanceBiosTicks(LevelSimulation.PitTicksPerGameFrame);
        else session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame);
    }

    private void RestorePreviousTickCursorSuppression()
    {
        var mask = runtime.Core.CursorSave.PrevTickCursorSuppressMask;
        ref var cf = ref runtime.Core.CursorFrame;
        cf.SuppressCursorUntilNextTick = (mask & 1) != 0;
        cf.LastTickSuppressViewportCursor = (mask & 2) != 0;
    }

    private void DrainAndUpdateAudio()
    {
        audioController.DrainLevelSounds();
        audioController.UpdateDynamicMusic();
    }
}
