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
    /// <summary>
    /// Steps one 20-minute field-rest slice before dispatching a same-tick keyboard UI action; returns true if the slice
    /// ended the tick early (ambush, dream, death, or rest completion), and sets <paramref name="died"/> on player death.
    /// </summary>
    public bool TryStepFieldRestBeforeUiAction(LevelUiAction uiAction, bool deferClockMinuteTick, out bool died)
    {
        died = false;
        runtime.Modal.RestState.ActiveFieldRestInterruptRequested = false;
        var isCountdown = sim.ClockAndRest.IsCountdownRest;
        var bannerHoursBefore = sim.ClockAndRest.ActiveRestHours;
        var dirtyBeforeSlice = session.Player.Hud.HudPortraitDirtySerial;
        var res = StepCampSliceWithEncounters(
            isCountdown, out var triggeredJagarTextId, out var triggeredJagarTableRow, out var ambushText);
        sim.Motor.SetLevitateActive(sim.Motor.IsLevitating);
        renderHelper.RenderHub.LightEngine.UpdatePlayerLightRadius();

        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;
        var bannerText = sim.ClockAndRest.FormatActiveRestBanner(isCountdown, bannerHoursBefore);

        if (triggeredJagarTextId > 0)
        {
            BeginJagarAmbushVision(bannerText, triggeredJagarTextId, triggeredJagarTableRow);
            return true;
        }

        if (!res.InterruptedByDeath && !string.IsNullOrEmpty(ambushText))
        {
            OpenFieldRestQuestAmbushModal(framebuffer, bufs, bannerText, ambushText);
            return true;
        }

        if (res.InterruptedByDeath || !sim.ClockAndRest.IsResting)
        {
            var hudDirtyInSlice = session.Player.Hud.HudPortraitDirtySerial != dirtyBeforeSlice;

            if (res.InterruptedByDeath)
            {
                SyncSkyAndDrawPagePalette();
                PresentFieldRestBannerFrame(framebuffer, bufs, bannerText, hudDirtyInSlice);
            }
            else PrepareDeferredFinalRestFrame(bufs, bannerText);

            died = FinishFieldRestSliceOutcome(res, isCountdown, framebuffer);
            return true;
        }

        if (!deferClockMinuteTick)
            SyncSkyAndDrawPagePalette();

        runtime.Modal.RestState.ActiveRestBannerText = bannerText;

        if (uiAction == LevelUiAction.CampRest)
        {
            DrawRestWeaponIfDrawn(bufs.DrawPage);
            renderHelper.RenderHub.HudRenderer.DrawHeldKeys(bufs.DrawPage);
            renderHelper.RenderHub.HudRenderer.DrawPartyFaces(bufs.DrawPage);
        }

        renderHelper.RenderHub.HudRenderer.DrawRestBanner(bufs.DrawPage, bannerText);

        if (!deferClockMinuteTick)
            sim.Simulation.StepDeferredClockMinuteTick();

        return false;
    }

    /// <summary>Steps one of the three bedroom ticks following a tavern rest fade before opening the wake-up modal.</summary>
    public void StepPendingTavernRestTick()
    {
        ref var rest = ref runtime.Modal.RestState;
        rest.PendingTavernRestStepsRemaining--;

        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;
        DrawRestWeaponIfDrawn(bufs.DrawPage);
        renderHelper.RenderHub.HudRenderer.DrawHeldKeys(bufs.DrawPage);
        renderHelper.RenderHub.HudRenderer.DrawPartyFaces(bufs.DrawPage);
        LevelPlayWorldLookup.ClearRow146(bufs.DrawPage);
        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, renderHelper.ResolvePresentViewShake());
        renderHelper.RenderHub.ModernRenderer?.CommitPresentedSnapshot();
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;

        if (rest.PendingTavernRestStepsRemaining > 0)
        {
            var input = renderHelper.RenderHub.Input;
            renderHelper.RenderHub.HudRenderer.DrawCursorOverlay(framebuffer, input.CursorPosition, input.ActiveCursorRegion);
            sim.Simulation.StepDeferredClockMinuteTick();
            session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame);
            DrainAndUpdateAudio();
            return;
        }

        var restedHours = rest.PendingTavernRestHours;
        var isCountdown = rest.PendingTavernRestIsCountdown;
        rest.PendingTavernRestHours = 0;
        sim.Simulation.StepDeferredClockMinuteTick();
        sim.ClockAndRest.EndRest();
        var banner = restedHours == 1 ? "1 hour passed..." : $"{restedHours} hours passed...";
        rest.ActiveRestBannerText = banner;
        var restMsgs = renderHelper.Content.Catalog.Tables.Domains.LevelSim.RestAndVision.RestMessages;
        var roomExpiredNotFull = !isCountdown && !sim.ClockAndRest.IsRestFullyRecovered();
        var wakeMsg = isCountdown ? restMsgs.Done : (roomExpiredNotFull ? restMsgs.RoomExpired : restMsgs.Rested);
        renderHelper.RenderHub.HudRenderer.DrawRestBanner(framebuffer, banner);

        ref var df = ref runtime.Modal.DissolveFlags;
        df.ModalHasPreSavedVram = false;
        df.ModalDrawHudOnDismiss = true;
        var wakeOptions = roomExpiredNotFull
            ? new PlayMessageBoxOptions(
                0x60,
                ClassicFramebuffer.Height,
                5,
                CompleteTavernRestDismiss,
                false,
                PlayMessageFont.Arena,
                null,
                false)
            : PlayMessageBoxOptions.FontA(ClassicFramebuffer.Height, CompleteTavernRestDismiss);
        messageBox.OpenMessageBox(wakeMsg, wakeOptions);
        DrainAndUpdateAudio();
    }

    /// <summary>Steps one real-time field camping frame; returns true if the caller must run post-tick checks (death).</summary>
    public bool StepActiveFieldRestFrame()
    {
        if (sim.Ai.LatchedNearCreatureCount > 0)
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
        renderHelper.RenderHub.HudRenderer.FreezePortraitRecovery = false;
        session.Player.Hud.HudPortraitDirty = true;
        runtime.Modal.RestState.ActiveFieldRestInterruptRequested = false;
        runtime.Modal.RestState.ActiveRestBannerText = null;
        var modalClipBottom = runtime.Core.CursorSave.ActiveClipBottom;
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;

        runtime.ModalBuffers.PreTickVramPixels.AsSpan().CopyTo(bufs.ModalDissolveFromPixels);
        ref var df = ref runtime.Modal.DissolveFlags;
        df.ModalHasPreSavedVram = true;
        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, renderHelper.ResolvePresentViewShake());
        renderHelper.RenderHub.ModernRenderer?.CommitPresentedSnapshot();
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
                    sim.Motor.Messages.StepEffectMessageTimer();
                    ApplyDeferredFogOverlayIfActive(bufs.DrawPage);
                    renderHelper.RenderHub.HudRenderer.DrawHudPanelAndBars(framebuffer);
                    renderHelper.RenderHub.SkyRenderer.ResetWeatherDrops();
                    framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);

                    if (renderHelper.RenderHub.Input.CursorPosition.Y >= LevelClassicHudRenderer.HudTopY)
                        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;

                    sim.Simulation.StepDeferredClockMinuteTick();
                    session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame);
                }));
        DrainAndUpdateAudio();
    }

    private void CompleteTavernRestDismiss()
    {
        runtime.Modal.RestState.ActiveRestBannerText = null;
        session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame);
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

    private void HandlePlayerInterruptedFieldRest()
    {
        runtime.Modal.RestState.ActiveFieldRestInterruptRequested = false;
        runtime.Modal.RestState.ActiveRestBannerText = null;
        sim.ClockAndRest.EndRest();
        runtime.Core.CursorSave.ActiveClipBottom = ClassicFramebuffer.Height;
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;
        DrawRestWeaponIfDrawn(bufs.DrawPage);
        renderHelper.RenderHub.HudRenderer.DrawHeldKeys(bufs.DrawPage);
        renderHelper.RenderHub.HudRenderer.DrawPartyFaces(bufs.DrawPage);
        ApplyDeferredFogOverlayIfActive(bufs.DrawPage);
        LevelPlayWorldLookup.ClearRow146(bufs.DrawPage);
        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, renderHelper.ResolvePresentViewShake());
        renderHelper.RenderHub.ModernRenderer?.CommitPresentedSnapshot();
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;

        if (!(sim.Motor.IsFalling || sim.Motor.IsJumping))
        {
            var input = renderHelper.RenderHub.Input;
            renderHelper.RenderHub.HudRenderer.DrawCursorOverlay(framebuffer, input.CursorPosition, input.ActiveCursorRegion);
            runtime.Core.CursorFrame.BarCursorShown = input.CursorPosition.Y >= LevelClassicHudRenderer.HudTopY;
        }

        if (!sim.Doors.HasPendingTransition)
            sim.Ai.TickTownsfolkReturn(false);

        sim.Simulation.StepDeferredClockMinuteTick();
        session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame);
        DrainAndUpdateAudio();
    }

    private bool StepFieldRestSliceAndPresent()
    {
        var isCountdown = sim.ClockAndRest.IsCountdownRest;
        var bannerHoursBefore = sim.ClockAndRest.ActiveRestHours;
        var dirtyBeforeSlice = session.Player.Hud.HudPortraitDirtySerial;
        var res = StepCampSliceWithEncounters(
            isCountdown, out var triggeredJagarTextId, out var triggeredJagarTableRow, out var ambushText);
        sim.Motor.SetLevitateActive(sim.Motor.IsLevitating);
        renderHelper.RenderHub.LightEngine.UpdatePlayerLightRadius();

        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;
        var bannerText = sim.ClockAndRest.FormatActiveRestBanner(isCountdown, bannerHoursBefore);

        if (triggeredJagarTextId > 0)
        {
            BeginJagarAmbushVision(bannerText, triggeredJagarTextId, triggeredJagarTableRow);
            return false;
        }

        if (!res.InterruptedByDeath && !string.IsNullOrEmpty(ambushText))
        {
            OpenFieldRestQuestAmbushModal(framebuffer, bufs, bannerText, ambushText);
            return false;
        }

        var hudDirtyInSlice = session.Player.Hud.HudPortraitDirtySerial != dirtyBeforeSlice;

        if (res.InterruptedByDeath || sim.ClockAndRest.IsResting)
        {
            SyncSkyAndDrawPagePalette();
            PresentFieldRestBannerFrame(framebuffer, bufs, bannerText, hudDirtyInSlice);
            return FinishFieldRestSliceOutcome(res, isCountdown, framebuffer);
        }

        PrepareDeferredFinalRestFrame(bufs, bannerText);
        return FinishFieldRestSliceOutcome(res, isCountdown, framebuffer);
    }

    private void SyncSkyAndDrawPagePalette()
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

    private RestHoursResult StepCampSliceWithEncounters(
        bool isCountdown,
        out int jagarTextId,
        out int jagarTableRow,
        out string? ambushText)
    {
        var textId = 0;
        var tableRow = -1;
        string? expandedAmbush = null;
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

                if (enc.IsQuestAmbush)
                    expandedAmbush = LevelQuestAmbushText.ExpandAndWrap(session.Content, session, in enc);
            });
        jagarTextId = textId;
        jagarTableRow = tableRow;
        ambushText = expandedAmbush;
        return res;
    }

    private void OpenFieldRestQuestAmbushModal(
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

    private void BeginJagarAmbushVision(string bannerText, int jagarTextId, int jagarTableRow)
    {
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;
        var shake = renderHelper.ResolvePresentViewShake();
        var savedVga = framebuffer.Pixels.ToArray();
        var hudStart = LevelClassicHudRenderer.HudTopY * ClassicFramebuffer.Width;
        framebuffer.Pixels[hudStart..].CopyTo(bufs.WorldHudNoCursorPixels.AsSpan(hudStart));
        bufs.DrawPage.SetPaletteRgb6(framebuffer.PaletteRgb6);
        bufs.WorldHudNoCursorPixels.AsSpan().CopyTo(bufs.SavedJagarCleanBackdropPixels);
        bufs.WorldHudNoCursorPixels.AsSpan().CopyTo(framebuffer.Pixels);
        DrawRestWeaponIfDrawn(bufs.DrawPage);
        renderHelper.RenderHub.HudRenderer.DrawHeldKeys(bufs.DrawPage);
        renderHelper.RenderHub.HudRenderer.DrawPartyFaces(bufs.DrawPage);
        renderHelper.RenderHub.HudRenderer.DrawRestBanner(bufs.DrawPage, bannerText);
        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, shake);
        framebuffer.Pixels.CopyTo(bufs.SavedSubscreenRestorePixels);
        savedVga.AsSpan().CopyTo(framebuffer.Pixels);
        runtime.Core.CursorSave.HasSavedSubscreenRestore = true;
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        RestorePreviousTickCursorSuppression();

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

    private void PrepareDeferredFinalRestFrame(LevelPlayBuffers bufs, string bannerText)
    {
        runtime.Modal.RestState.ActiveRestBannerText = bannerText;
        renderHelper.RenderHub.HudRenderer.DrawRestBanner(bufs.DrawPage, bannerText);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
    }

    private void PresentFieldRestBannerFrame(
        ClassicFramebuffer framebuffer,
        LevelPlayBuffers bufs,
        string bannerText,
        bool hudDirtyInSlice)
    {
        runtime.Modal.RestState.ActiveRestBannerText = bannerText;
        DrawRestWeaponIfDrawn(bufs.DrawPage);
        renderHelper.RenderHub.HudRenderer.DrawHeldKeys(bufs.DrawPage);
        renderHelper.RenderHub.HudRenderer.DrawPartyFaces(bufs.DrawPage);
        renderHelper.RenderHub.HudRenderer.DrawRestBanner(bufs.DrawPage, bannerText);

        if (sim.ClockAndRest.IsResting)
        {
            var camTile = new Vec2i(sim.Motor.CameraPosition.X >> 7, sim.Motor.CameraPosition.Y >> 7);
            renderHelper.RenderHub.HudRenderer.DrawLevelText(bufs.DrawPage);
            renderHelper.RenderHub.HudRenderer.DrawHudMessage(bufs.DrawPage);
            renderHelper.RenderHub.HudRenderer.DrawEffectMessage(bufs.DrawPage, camTile);
            sim.Motor.Messages.StepTimers(camTile);
        }

        ApplyDeferredFogOverlayIfActive(bufs.DrawPage);
        LevelPlayWorldLookup.ClearRow146(bufs.DrawPage);
        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, renderHelper.ResolvePresentViewShake());
        renderHelper.RenderHub.ModernRenderer?.CommitPresentedSnapshot();

        if (hudDirtyInSlice)
        {
            runtime.Core.CursorSave.ActiveClipBottom = ClassicFramebuffer.Height;
            renderHelper.RenderHub.HudRenderer.DrawHudPanelAndBars(framebuffer);
            renderHelper.RenderHub.SkyRenderer.ResetWeatherDrops();
        }

        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
    }

    private void BeginFieldRestDreamVision(RestHoursResult res, bool isCountdown)
    {
        var bufs = runtime.Buffers;

        if (res.Dream.FirstDreamTextId <= 0)
        {
            bufs.WorldHudNoCursorPixels.AsSpan().CopyTo(bufs.SavedSubscreenRestorePixels);
            LevelPlayWorldLookup.ClearRow146(bufs.DrawPage);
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

        if (renderHelper.MenuHost.IsModernUiActive || !isCountdown)
            OpenFieldRestCompletionModal(doneMsg);
        else runtime.Buffers.Fade.StartFullHold(10, () => OpenFieldRestCompletionModal(doneMsg));

        DrainAndUpdateAudio();
    }

    private void OpenFieldRestCompletionModal(string doneMsg)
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
        messageBox.OpenMessageBox(doneMsg, PlayMessageBoxOptions.FontA(modalClipBottom, CompleteFieldRestDismiss));
    }

    private void CompleteFieldRestDismiss()
    {
        runtime.Modal.RestState.ActiveRestBannerText = null;
        runtime.Core.CursorSave.ActiveClipBottom = ClassicFramebuffer.Height;

        if (!sim.Doors.HasPendingTransition)
            sim.Ai.TickTownsfolkReturn(false);

        SyncSkyAndDrawPagePalette();
        ApplyDeferredFogOverlayIfActive(runtime.Buffers.DrawPage);

        if (session.Clock.HasElapsedMinute
            && sim.ClockAndRest.RunLevelUpCheck(out var levelsGained, out _, out _, deferBonusRoll: true))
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
        renderHelper.RenderHub.SkyRenderer.ResetWeatherDrops();
        renderHelper.RenderHudOverlaysPreservingWeapon(
            framebuffer, renderHelper.RenderHub.Input.CursorPosition, true,
            runtime.Core.CursorSave.SavedFadeCursorRegion, HudRenderOptions.OverlaysOnly);
        LevelPlayWorldLookup.ClearRow146(framebuffer);
        framebuffer.Pixels.CopyTo(runtime.Buffers.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.LastTickSuppressViewportCursor = sim.Motor.IsFalling || sim.Motor.IsJumping;
        var camTile = new Vec2i(sim.Motor.CameraPosition.X >> 7, sim.Motor.CameraPosition.Y >> 7);
        sim.Motor.Messages.StepLevelAndEffectTimers(camTile);
        var hadElapsedMinute = session.Clock.HasElapsedMinute;
        sim.Simulation.StepDeferredClockMinuteTick();

        if (hadElapsedMinute)
        {
            hud.DrawStatusBars(framebuffer);
            framebuffer.Pixels.CopyTo(runtime.Buffers.WorldHudNoCursorPixels);
        }

        session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame);
    }

    private void DrawRestWeaponIfDrawn(ClassicFramebuffer drawPage)
    {
        if (sim.Motor.IsWeaponDrawn)
            renderHelper.RenderHub.HudRenderer.DrawFirstPersonWeaponReadOnly(drawPage);
    }

    private void ApplyDeferredFogOverlayIfActive(ClassicFramebuffer drawPage)
    {
        var render = renderHelper.RenderHub;

        if (render.Renderer3D.DeferFogOverlayToPostPhysics && render.LightEngine.IsFogOverlayActive)
            render.LightEngine.ApplyFogOverlay(drawPage, LevelClassic3DRenderer.ViewportHeight - 1);
    }
}
