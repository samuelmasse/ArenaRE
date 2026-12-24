namespace ArenaRE;

/// <summary>Steps active real-time field camping frames, rest interruptions, and tavern bedroom rest ticks.</summary>
[Level]
public class LevelPlayFieldRestRunner(
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper,
    LevelPlayMessageBoxController messageBox,
    LevelPlayAudioController audioController,
    LevelPlayFieldRestOutcomes outcomes,
    LevelPlayTavernRestRunner tavernRest)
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

        if (TryHandleFieldRestInterruptOrEnd(
            res, isCountdown, dirtyBeforeSlice, triggeredJagarTextId, triggeredJagarTableRow,
            ambushText, bannerText, framebuffer, bufs, out died))
        {
            return true;
        }

        DrawOngoingFieldRestUiBanner(uiAction, deferClockMinuteTick, bannerText, bufs);
        return false;
    }

    /// <summary>Steps one of the three bedroom ticks following a tavern rest fade before opening the wake-up modal.</summary>
    public void StepPendingTavernRestTick() => tavernRest.StepPendingTavernRestTick();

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

    private bool TryHandleFieldRestInterruptOrEnd(
        RestHoursResult res,
        bool isCountdown,
        int dirtyBeforeSlice,
        int triggeredJagarTextId,
        int triggeredJagarTableRow,
        string? ambushText,
        string bannerText,
        ClassicFramebuffer framebuffer,
        LevelPlayBuffers bufs,
        out bool died)
    {
        died = false;

        if (triggeredJagarTextId > 0)
        {
            outcomes.BeginJagarAmbushVision(bannerText, triggeredJagarTextId, triggeredJagarTableRow);
            return true;
        }

        if (!res.InterruptedByDeath && !string.IsNullOrEmpty(ambushText))
        {
            outcomes.OpenFieldRestQuestAmbushModal(framebuffer, bufs, bannerText, ambushText);
            return true;
        }

        if (!res.InterruptedByDeath && sim.ClockAndRest.IsResting)
            return false;

        var hudDirtyInSlice = session.Player.Hud.HudPortraitDirtySerial != dirtyBeforeSlice;

        if (res.InterruptedByDeath)
        {
            outcomes.SyncSkyAndDrawPagePalette();
            PresentFieldRestBannerFrame(framebuffer, bufs, bannerText, hudDirtyInSlice);
        }
        else PrepareDeferredFinalRestFrame(framebuffer, bufs, bannerText);

        died = outcomes.FinishFieldRestSliceOutcome(res, isCountdown, framebuffer);
        return true;
    }

    private void DrawOngoingFieldRestUiBanner(
        LevelUiAction uiAction,
        bool deferClockMinuteTick,
        string bannerText,
        LevelPlayBuffers bufs)
    {
        if (!deferClockMinuteTick)
            outcomes.SyncSkyAndDrawPagePalette();

        runtime.Modal.RestState.ActiveRestBannerText = bannerText;

        if (uiAction == LevelUiAction.CampRest)
        {
            outcomes.DrawRestWeaponIfDrawn(bufs.DrawPage);
            renderHelper.RenderHub.HudRenderer.DrawHeldKeys(bufs.DrawPage);
            renderHelper.RenderHub.HudRenderer.DrawPartyFaces(bufs.DrawPage);
        }

        renderHelper.RenderHub.HudRenderer.DrawRestBanner(bufs.DrawPage, bannerText);

        if (!deferClockMinuteTick)
            sim.Simulation.StepDeferredClockMinuteTick();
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
        LevelHudPanelRenderer.CopyStatusBarColumns(framebuffer.Pixels, bufs.ModalDissolveFromPixels);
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
                () => CompleteEnemiesInterruptedDismiss(framebuffer, bufs)));
        DrainAndUpdateAudio();
    }

    private void CompleteEnemiesInterruptedDismiss(ClassicFramebuffer framebuffer, LevelPlayBuffers bufs)
    {
        runtime.Core.CursorSave.ActiveClipBottom = ClassicFramebuffer.Height;
        sim.Motor.Messages.StepLevelAndEffectTimers(new(sim.Motor.CameraPosition.X >> 7, sim.Motor.CameraPosition.Y >> 7));
        outcomes.ApplyDeferredFogOverlayIfActive(bufs.DrawPage);
        renderHelper.RenderHub.HudRenderer.DrawHudPanelAndBars(framebuffer);
        renderHelper.RenderHub.SkyRenderer.ResetWeatherDrops();
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);

        if (renderHelper.RenderHub.Input.CursorPosition.Y >= LevelClassicHudRenderer.HudTopY)
            runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;

        sim.Simulation.StepDeferredClockMinuteTick();
        session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame);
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
        outcomes.DrawRestWeaponIfDrawn(bufs.DrawPage);
        renderHelper.RenderHub.HudRenderer.DrawHeldKeys(bufs.DrawPage);
        renderHelper.RenderHub.HudRenderer.DrawPartyFaces(bufs.DrawPage);
        outcomes.ApplyDeferredFogOverlayIfActive(bufs.DrawPage);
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
            outcomes.BeginJagarAmbushVision(bannerText, triggeredJagarTextId, triggeredJagarTableRow);
            return false;
        }

        if (!res.InterruptedByDeath && !string.IsNullOrEmpty(ambushText))
        {
            outcomes.OpenFieldRestQuestAmbushModal(framebuffer, bufs, bannerText, ambushText);
            return false;
        }

        var hudDirtyInSlice = session.Player.Hud.HudPortraitDirtySerial != dirtyBeforeSlice;

        if (res.InterruptedByDeath || sim.ClockAndRest.IsResting)
        {
            outcomes.SyncSkyAndDrawPagePalette();
            PresentFieldRestBannerFrame(framebuffer, bufs, bannerText, hudDirtyInSlice);
            return outcomes.FinishFieldRestSliceOutcome(res, isCountdown, framebuffer);
        }

        PrepareDeferredFinalRestFrame(framebuffer, bufs, bannerText);
        return outcomes.FinishFieldRestSliceOutcome(res, isCountdown, framebuffer);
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

    private void PrepareDeferredFinalRestFrame(ClassicFramebuffer framebuffer, LevelPlayBuffers bufs, string bannerText)
    {
        var hudStart = LevelClassicHudRenderer.HudTopY * ClassicFramebuffer.Width;
        framebuffer.Pixels[hudStart..].CopyTo(bufs.WorldHudNoCursorPixels.AsSpan(hudStart));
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
        outcomes.DrawRestWeaponIfDrawn(bufs.DrawPage);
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

        outcomes.ApplyDeferredFogOverlayIfActive(bufs.DrawPage);
        LevelPlayWorldLookup.ClearRow146(bufs.DrawPage);
        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, renderHelper.ResolvePresentViewShake());
        renderHelper.RenderHub.ModernRenderer?.CommitPresentedSnapshot();

        if (hudDirtyInSlice)
        {
            runtime.Core.CursorSave.ActiveClipBottom = ClassicFramebuffer.Height;
            renderHelper.RenderHub.HudRenderer.FreezePortraitRecovery = false;
            renderHelper.RenderHub.HudRenderer.DrawHudPanelAndBars(framebuffer);
            renderHelper.RenderHub.HudRenderer.FreezePortraitRecovery = sim.ClockAndRest.IsResting;
            renderHelper.RenderHub.SkyRenderer.ResetWeatherDrops();
        }

        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
    }
}
