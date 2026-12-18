namespace ArenaRE;

/// <summary>Steps active real-time field camping frames, tavern bedroom rest ticks, dream visions, and Jagar ambushes.</summary>
[Level]
public class LevelPlayFieldRestRunner(
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper,
    LevelPlayMessageBoxController messageBox,
    LevelPlayAudioController audioController,
    LevelPlayTransitionController transitions,
    LevelPlayLevelUpController levelUp)
{
    /// <summary>Executes one immediate 20-minute slice when pressing R while field camping before opening Camp Options.</summary>
    public void StepImmediateCampHotkeySlice()
    {
        runtime.Modal.RestState.ActiveFieldRestInterruptRequested = false;
        var isCountdown = sim.ClockAndRest.IsCountdownRest;
        var bannerHoursBefore = sim.ClockAndRest.ActiveRestHours;
        sim.ClockAndRest.StepCamp20MinSlice(
            isCountdown,
            onEncounterTriggered: enc => sim.Ai.StartQuestEncounter(enc.Count, enc.CreatureType, enc.Level));

        SyncSkyAndDrawPagePalette();

        var bannerText = sim.ClockAndRest.FormatActiveRestBanner(isCountdown, bannerHoursBefore);
        var fontA = renderHelper.MenuHost.Ui.FontA;

        if (fontA != null && !string.IsNullOrEmpty(bannerText))
            runtime.Buffers.DrawPage.DrawTextCentered(fontA, bannerText, ClassicFramebuffer.Width / 2, 20, 0x3E);

        sim.Simulation.StepDeferredClockMinuteTick();
    }

    /// <summary>Steps one of the three bedroom ticks following a tavern rest fade before opening the wake-up modal.</summary>
    public void StepPendingTavernRestTick()
    {
        ref var rest = ref runtime.Modal.RestState;
        rest.PendingTavernRestStepsRemaining--;

        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;
        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, renderHelper.ResolvePresentViewShake());
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;

        if (rest.PendingTavernRestStepsRemaining > 0)
        {
            var input = renderHelper.RenderHub.Input;
            renderHelper.RenderHub.HudRenderer.DrawCursorOverlay(framebuffer, input.CursorPosition, input.ActiveCursorRegion);
            session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame);
            audioController.DrainLevelSounds();
            audioController.UpdateDynamicMusic();
            return;
        }

        var restedHours = rest.PendingTavernRestHours;
        var isCountdown = rest.PendingTavernRestIsCountdown;
        sim.ClockAndRest.EndRest();
        var banner = restedHours == 1 ? "1 hour passed..." : $"{restedHours} hours passed...";
        var restMsgs = renderHelper.Content.Catalog.Tables.Domains.LevelSim.RestAndVision.RestMessages;
        var wakeMsg = isCountdown ? restMsgs.Done : restMsgs.Rested;
        var fontA = renderHelper.MenuHost.Ui.FontA;

        if (fontA != null && !string.IsNullOrEmpty(banner))
            framebuffer.DrawTextCentered(fontA, banner, ClassicFramebuffer.Width / 2, 20, 0x3E);

        ref var df = ref runtime.Modal.DissolveFlags;
        df.ModalHasPreSavedVram = false;
        df.ModalDrawHudOnDismiss = true;
        messageBox.OpenMessageBox(
            wakeMsg,
            PlayMessageBoxOptions.FontA(
                ClassicFramebuffer.Height,
                () => session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame)));
        audioController.DrainLevelSounds();
        audioController.UpdateDynamicMusic();
    }

    /// <summary>Steps one real-time field camping frame; returns true if the caller must run post-tick checks (death).</summary>
    public bool StepActiveFieldRestFrame()
    {
        if (sim.ClockAndRest.HasHostileEnemiesNearby())
        {
            HandleEnemiesInterruptedFieldRest();
            return false;
        }

        if (runtime.Modal.RestState.ActiveFieldRestInterruptRequested)
        {
            HandlePlayerInterruptedFieldRest();
            return false;
        }

        return StepFieldRestSliceAndPresent();
    }

    private void HandleEnemiesInterruptedFieldRest()
    {
        sim.ClockAndRest.EndRest();
        runtime.Modal.RestState.ActiveFieldRestInterruptRequested = false;
        var modalClipBottom = runtime.Core.CursorSave.ActiveClipBottom;
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;

        framebuffer.Pixels.CopyTo(bufs.ModalDissolveFromPixels);
        ref var df = ref runtime.Modal.DissolveFlags;
        df.ModalHasPreSavedVram = true;
        LevelPlayWorldLookup.ClearRow146(bufs.DrawPage);
        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, renderHelper.ResolvePresentViewShake());
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;

        var enemyMsg = renderHelper.Content.Catalog.Tables.Domains.LevelSim.RestAndVision.RestMessages.EnemiesInterrupted;
        df.ModalDrawHudOnDismiss = true;
        messageBox.OpenMessageBox(
            enemyMsg,
            PlayMessageBoxOptions.FontA(
                modalClipBottom,
                () =>
                {
                    runtime.Core.CursorSave.ActiveClipBottom = ClassicFramebuffer.Height;
                    sim.Simulation.StepDeferredClockMinuteTick();
                    session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame);
                }));
        audioController.DrainLevelSounds();
        audioController.UpdateDynamicMusic();
    }

    private void HandlePlayerInterruptedFieldRest()
    {
        runtime.Modal.RestState.ActiveFieldRestInterruptRequested = false;
        sim.ClockAndRest.EndRest();
        runtime.Core.CursorSave.ActiveClipBottom = ClassicFramebuffer.Height;
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;
        LevelPlayWorldLookup.ClearRow146(bufs.DrawPage);
        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, renderHelper.ResolvePresentViewShake());
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        sim.Simulation.StepDeferredClockMinuteTick();
        session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame);
        audioController.DrainLevelSounds();
        audioController.UpdateDynamicMusic();
    }

    private bool StepFieldRestSliceAndPresent()
    {
        var isCountdown = sim.ClockAndRest.IsCountdownRest;
        var bannerHoursBefore = sim.ClockAndRest.ActiveRestHours;
        var res = StepCampSliceWithEncounters(isCountdown, out var triggeredJagarTextId, out var triggeredJagarTableRow);

        SyncSkyAndDrawPagePalette();
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;

        var bannerText = sim.ClockAndRest.FormatActiveRestBanner(isCountdown, bannerHoursBefore);

        if (triggeredJagarTextId > 0)
        {
            BeginJagarAmbushVision(bannerText, triggeredJagarTextId, triggeredJagarTableRow);
            return false;
        }

        PresentFieldRestBannerFrame(framebuffer, bufs, bannerText);
        return FinishFieldRestSliceOutcome(res, isCountdown, framebuffer);
    }

    private void SyncSkyAndDrawPagePalette()
    {
        var framebuffer = renderHelper.MenuHost.Screen;
        var sky = renderHelper.RenderHub.SkyRenderer;
        sky.UpdateSkyColors(framebuffer);
        sky.UpdateOutdoorLight(framebuffer);
        runtime.Buffers.DrawPage.SetPaletteRgb6(framebuffer.PaletteRgb6);
    }

    private RestHoursResult StepCampSliceWithEncounters(
        bool isCountdown,
        out int jagarTextId,
        out int jagarTableRow)
    {
        var textId = 0;
        var tableRow = -1;
        var res = sim.ClockAndRest.StepCamp20MinSlice(
            isCountdown,
            onEncounterTriggered: enc =>
            {
                if (enc.JagarWarningTextId > 0)
                {
                    textId = enc.JagarWarningTextId;
                    tableRow = enc.TableRow;
                    return;
                }

                sim.Ai.StartQuestEncounter(enc.Count, enc.CreatureType, enc.Level);
            });
        jagarTextId = textId;
        jagarTableRow = tableRow;
        return res;
    }

    private bool FinishFieldRestSliceOutcome(RestHoursResult res, bool isCountdown, ClassicFramebuffer framebuffer)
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

        var input = renderHelper.RenderHub.Input;
        renderHelper.RenderHub.HudRenderer.DrawCursorOverlay(framebuffer, input.CursorPosition, input.ActiveCursorRegion);
        sim.Simulation.StepDeferredClockMinuteTick();
        session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame);
        audioController.DrainLevelSounds();
        audioController.UpdateDynamicMusic();
        return false;
    }

    private void BeginJagarAmbushVision(string bannerText, int jagarTextId, int jagarTableRow)
    {
        sim.ClockAndRest.EndRest();
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;
        var shake = renderHelper.ResolvePresentViewShake();
        LevelPlayWorldLookup.ClearRow146(bufs.DrawPage);
        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, shake);
        framebuffer.Pixels.CopyTo(bufs.SavedJagarCleanBackdropPixels);

        var fontA = renderHelper.MenuHost.Ui.FontA;

        if (fontA != null && !string.IsNullOrEmpty(bannerText))
            bufs.DrawPage.DrawTextCentered(fontA, bannerText, ClassicFramebuffer.Width / 2, 20, 0x3E);

        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, shake);
        framebuffer.Pixels.CopyTo(bufs.SavedSubscreenRestorePixels);
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorSave.HasSavedSubscreenRestore = true;
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;

        ref var story = ref runtime.Modal.StoryState;
        story.PendingAfterDreamWakeMessage =
            renderHelper.Content.Catalog.Tables.Domains.LevelSim.RestAndVision.RestMessages.EnemiesInterrupted;
        story.PendingAfterJagarWarningRestore = true;
        story.PendingJagarEncounterTableRow = jagarTableRow;

        var warningIdx = Math.Max(0, jagarTextId - VisionCatalog.FirstJagarWarningTemplateId);
        var jagarReq = VisionRequest.CreateJagarWarning(warningIdx);
        audioController.DrainLevelSounds();
        transitions.StartVisionFade(
            jagarReq, ClassicPaletteFade.ReadPaletteLeadRetraces,
            ClassicPaletteFade.DefaultFadeOutSteps, ClassicPaletteFade.FastFadeRetraces);
    }

    private void PresentFieldRestBannerFrame(ClassicFramebuffer framebuffer, LevelPlayBuffers bufs, string bannerText)
    {
        var fontA = renderHelper.MenuHost.Ui.FontA;

        if (fontA != null && !string.IsNullOrEmpty(bannerText))
            bufs.DrawPage.DrawTextCentered(fontA, bannerText, ClassicFramebuffer.Width / 2, 20, 0x3E);

        LevelPlayWorldLookup.ClearRow146(bufs.DrawPage);
        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, renderHelper.ResolvePresentViewShake());

        if (session.Player.Vitals.Hp <= session.Player.Vitals.MaxHp / 10)
            renderHelper.RenderHub.HudRenderer.DrawHudPanelAndBars(framebuffer);

        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
    }

    private void BeginFieldRestDreamVision(RestHoursResult res, bool isCountdown)
    {
        var input = renderHelper.RenderHub.Input;
        renderHelper.RenderHub.HudRenderer.DrawCursorOverlay(renderHelper.MenuHost.Screen, input.CursorPosition, input.ActiveCursorRegion);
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
        var framebuffer = renderHelper.MenuHost.Screen;
        var input = renderHelper.RenderHub.Input;
        renderHelper.RenderHub.HudRenderer.DrawCursorOverlay(framebuffer, input.CursorPosition, input.ActiveCursorRegion);
        var restMsgs = renderHelper.Content.Catalog.Tables.Domains.LevelSim.RestAndVision.RestMessages;
        var doneMsg = isCountdown ? restMsgs.Done : restMsgs.Rested;

        runtime.Core.CursorSave.SavedFadeCursorRegion = input.ActiveCursorRegion;
        runtime.Buffers.Fade.StartFullHold(10, () => OpenFieldRestCompletionModal(doneMsg));
        audioController.DrainLevelSounds();
        audioController.UpdateDynamicMusic();
    }

    private void OpenFieldRestCompletionModal(string doneMsg)
    {
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;
        framebuffer.Pixels.CopyTo(bufs.ModalDissolveFromPixels);
        ref var df = ref runtime.Modal.DissolveFlags;
        df.ModalHasPreSavedVram = true;
        bufs.WorldHudNoCursorPixels.AsSpan().CopyTo(framebuffer.Pixels);
        var modalClipBottom = runtime.Core.CursorSave.ActiveClipBottom;
        df.ModalDrawHudOnDismiss = false;
        messageBox.OpenMessageBox(doneMsg, PlayMessageBoxOptions.FontA(modalClipBottom, CompleteFieldRestDismiss));
    }

    private void CompleteFieldRestDismiss()
    {
        runtime.Core.CursorSave.ActiveClipBottom = ClassicFramebuffer.Height;

        if (sim.ClockAndRest.RunLevelUpCheck(out var levelsGained, out _, out _, deferBonusRoll: true))
        {
            audioController.DrainLevelSounds();
            levelUp.OpenLevelUpNoticeModal(0, true, true, levelsGained);
            return;
        }

        var hud = renderHelper.RenderHub.HudRenderer;
        var framebuffer = renderHelper.MenuHost.Screen;
        hud.FreezePortraitRecovery = false;
        session.Player.Hud.HudPortraitDirty = true;
        hud.DrawHudPanelAndBars(framebuffer);
        renderHelper.RenderHudOverlaysPreservingWeapon(
            framebuffer, renderHelper.RenderHub.Input.CursorPosition, true,
            runtime.Core.CursorSave.SavedFadeCursorRegion, HudRenderOptions.OverlaysOnly);
        framebuffer.Pixels.CopyTo(runtime.Buffers.WorldHudNoCursorPixels);
        sim.Simulation.StepDeferredClockMinuteTick();
        session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame);
    }
}
