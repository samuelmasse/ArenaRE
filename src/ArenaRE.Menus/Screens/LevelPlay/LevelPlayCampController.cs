namespace ArenaRE;

/// <summary>Handles the Camp Options stacked menu, Camp Hours numeric prompt, and starting field or tavern rest.</summary>
[Level]
public class LevelPlayCampController(
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper,
    LevelPlayMessageBoxController messageBox,
    LevelPlayTransitionController transitions)
{
    /// <summary>Evaluates camp legality and opens either the Camp Options menu or a legality refusal message box.</summary>
    public void HandleCampAction()
    {
        RefreshCampLegality();
        var legality = runtime.Modal.RestState.ActiveCampLegality!.Value;

        if (!legality.CanRest)
        {
            var openCursorPos = renderHelper.RenderHub.Input.CursorPosition;
            var openCursorRegion = renderHelper.RenderHub.Input.ActiveCursorRegion;
            var reason = string.IsNullOrWhiteSpace(legality.BlockReason) ? "You can't camp here." : legality.BlockReason;
            messageBox.OpenMessageBox(
                reason,
                PlayMessageBoxOptions.FontA(
                    runtime.Core.CursorSave.ActiveClipBottom,
                    () =>
                    {
                        sim.Motor.Messages.StepTimers(new(sim.Motor.CameraPosition.X >> 7, sim.Motor.CameraPosition.Y >> 7));
                        RestorePreCampRefusalViewportCursor(openCursorPos, openCursorRegion);
                    }));
            return;
        }

        renderHelper.OpenModal(ActivePlayModal.CampRest);
    }

    /// <summary>Opens the camp hours prompt directly for Modern UI.</summary>
    public void ModernOpenHoursPrompt()
    {
        runtime.ModalBuffers.CampHoursEdit.Reset("4", newMaxLength: 3, newDigitsOnly: true, newEscExits: true);
        renderHelper.OpenModal(ActivePlayModal.CampHoursPrompt);
    }

    /// <summary>Starts resting for <paramref name="hours"/> hours directly for Modern UI.</summary>
    public void ModernRestForHours(int hours) => ExecuteRestHours(Math.Clamp(hours, 1, 999), isCountdown: true);

    /// <summary>Starts resting until fully healed directly for Modern UI.</summary>
    public void ModernRestUntilHealed() => BeginRestUntilHealed();

    /// <summary>Cancels the active Camp menu or hours prompt directly for Modern UI.</summary>
    public void ModernCancelCamp()
    {
        runtime.Core.Selection.Modal = ActivePlayModal.None;
        FlushNonFieldRestCampExit();
    }

    /// <summary>Polls the Camp Options menu (Rest for a while / Rest until healed).</summary>
    public void UpdateCampModal()
    {
        var host = renderHelper.MenuHost;
        var controls = host.Controls;
        var keyboard = host.Keyboard;
        var mouse = host.Mouse;
        var canClick = host.CanAcceptRawClick;

        if (controls.MenuCancel.WasPressed || (canClick && mouse.IsSecondaryPressed()))
        {
            runtime.Core.Selection.PendingCampFromHudBar = false;
            messageBox.DissolveCampMenuOut(FlushNonFieldRestCampExit);
            return;
        }

        var rects = renderHelper.ModalRenderer.Hits.CampRects;
        var cursor = renderHelper.RenderHub.Input.CursorPosition;
        var clicked = canClick && mouse.IsMainPressed();

        if (keyboard.IsKeyPressed(Keys.D1)
            || keyboard.IsKeyPressed(Keys.C)
            || (clicked && rects.Length >= 1 && AppMenuHost.ContainsInclusive(rects[0], cursor)))
        {
            messageBox.DissolveCampMenuOut(() =>
            {
                runtime.ModalBuffers.CampHoursEdit.Reset(string.Empty, newMaxLength: 3, newDigitsOnly: true, newEscExits: true);
                renderHelper.OpenModal(ActivePlayModal.CampHoursPrompt);
            });
            return;
        }

        if (keyboard.IsKeyPressed(Keys.D2)
            || keyboard.IsKeyPressed(Keys.U)
            || controls.MenuConfirm.WasPressed
            || (clicked && rects.Length >= 2 && AppMenuHost.ContainsInclusive(rects[1], cursor)))
        {
            messageBox.DissolveCampMenuOut(BeginRestUntilHealed);
        }
    }

    /// <summary>Polls the inline numeric camp hours prompt.</summary>
    public void UpdateCampHoursPromptModal()
    {
        if (renderHelper.MenuHost.CanAcceptRawClick && renderHelper.MenuHost.Mouse.IsSecondaryPressed())
        {
            runtime.Core.Selection.Modal = ActivePlayModal.None;
            FlushNonFieldRestCampExit();
            return;
        }

        var edit = runtime.ModalBuffers.CampHoursEdit;
        var res = edit.PollKeyboard(renderHelper.MenuHost.Keyboard);

        if (res == ClassicLineEditResult.Cancelled)
        {
            runtime.Core.Selection.Modal = ActivePlayModal.None;
            FlushNonFieldRestCampExit();
            return;
        }

        if (res != ClassicLineEditResult.Submitted)
            return;

        var raw = edit.Text;

        if (string.IsNullOrEmpty(raw))
        {
            runtime.Core.Selection.Modal = ActivePlayModal.None;
            FlushNonFieldRestCampExit();
            return;
        }

        if (!LevelClockAndRestSystem.ValidateRestHoursDigits(raw)
            || !int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var hours))
        {
            edit.Clear();
            return;
        }

        if (hours == 0)
        {
            runtime.Core.Selection.Modal = ActivePlayModal.None;
            FlushNonFieldRestCampExit();
            return;
        }

        ExecuteRestHours(hours, isCountdown: true);
    }

    private void RefreshCampLegality()
    {
        var legality = sim.ClockAndRest.EvaluateRestLegality();
        runtime.Modal.RestState.ActiveCampLegality = legality;
        runtime.Core.Selection.ActiveCampRoomHours =
            legality.IsTavernRoom && sim.ClockAndRest.TryLoadActiveRentedRoom(out _, out var remHours)
                ? remHours
                : 0;
    }

    private void BeginRestUntilHealed()
    {
        var legality = runtime.Modal.RestState.ActiveCampLegality ?? sim.ClockAndRest.EvaluateRestLegality();

        if (!legality.CanRest && !legality.IsIllegalCityRest)
        {
            FlushNonFieldRestCampExit();
            messageBox.OpenMessageBox(legality.BlockReason, PlayMessageBoxOptions.FontA(LevelClassicHudRenderer.HudTopY, null));
            return;
        }

        if (legality.IsIllegalCityRest)
        {
            ExecuteRestHours(1, isCountdown: false);
            return;
        }

        var neededHours = sim.ClockAndRest.ComputeHoursToFullRecovery(legality.IsTavernRoom, legality.RoomTier);

        if (neededHours <= 0)
        {
            FlushNonFieldRestCampExit();
            var noNeed = renderHelper.Content.Catalog.Tables.Domains.UiScreens.PlayUi.Hud.RestNoNeedMessage;
            messageBox.OpenMessageBox(noNeed, PlayMessageBoxOptions.FontA(LevelClassicHudRenderer.HudTopY, null));
            return;
        }

        if (legality.IsTavernRoom && runtime.Core.Selection.ActiveCampRoomHours > 0)
            neededHours = Math.Min(neededHours, runtime.Core.Selection.ActiveCampRoomHours);

        ExecuteRestHours(neededHours, isCountdown: false);
    }

    private void ExecuteRestHours(int maxHours, bool isCountdown)
    {
        var legality = sim.ClockAndRest.EvaluateRestLegality();

        if (!legality.CanRest && !legality.IsIllegalCityRest)
        {
            runtime.Core.Selection.Modal = ActivePlayModal.None;
            FlushNonFieldRestCampExit();
            messageBox.OpenMessageBox(legality.BlockReason, PlayMessageBoxOptions.FontA(LevelClassicHudRenderer.HudTopY, null));
            return;
        }

        if (legality.IsIllegalCityRest)
        {
            runtime.Core.Selection.Modal = ActivePlayModal.None;
            FlushNonFieldRestCampExit();
            sim.Ai.AlertCityGuards();
            sim.Motor.ShowMessage("Halt! Loitering is forbidden!", 75);
            return;
        }

        if (!legality.IsTavernRoom)
        {
            StartRealTimeFieldRest(maxHours, isCountdown);
            return;
        }

        ExecuteTavernRoomRest(maxHours, isCountdown, legality);
    }

    private void StartRealTimeFieldRest(int maxHours, bool isCountdown)
    {
        var openedFromHudBar = runtime.Core.Selection.PendingCampFromHudBar;
        runtime.Core.Selection.PendingCampFromHudBar = false;
        var dirtyBefore = session.Player.Hud.HudPortraitDirtySerial;
        sim.Ai.ClearAllActorsForRest();
        sim.ClockAndRest.StartFieldRest(maxHours, isCountdown);
        renderHelper.RenderHub.HudRenderer.FreezePortraitRecovery = true;
        runtime.Modal.RestState.ActiveFieldRestInterruptRequested = false;
        runtime.Core.CursorFrame.BarCursorShown = false;
        runtime.Core.Selection.Modal = ActivePlayModal.None;
        runtime.Core.Timing.FrameAccumulatorSeconds = 0.0;

        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;
        bufs.WorldHudNoCursorPixels.AsSpan().CopyTo(bufs.ModalDissolveFromPixels);
        var bannerHoursBefore = sim.ClockAndRest.ActiveRestHours;
        string? ambushText = null;

        void HandleCampEncounter(RolledEncounterInfo enc)
        {
            sim.Ai.StartQuestEncounter(enc.Count, enc.CreatureType, enc.Level);

            if (enc.IsQuestAmbush)
                ambushText = LevelQuestAmbushText.ExpandAndWrap(session.Content, session, in enc);
        }

        if (!isCountdown)
            sim.ClockAndRest.StepCamp20MinSlice(isCountdownMode: false, onEncounterTriggered: HandleCampEncounter);

        if (openedFromHudBar && sim.ClockAndRest.IsResting && !sim.ClockAndRest.HasHostileEnemiesNearby())
            sim.ClockAndRest.StepCamp20MinSlice(isCountdownMode: isCountdown, onEncounterTriggered: HandleCampEncounter);

        sim.Motor.Physics.SetFlag(PlayerPhysicsFlags.LevitateActive, sim.Motor.IsLevitating);
        SyncInitialRestSkyPalette(framebuffer, bufs.DrawPage);

        bufs.WorldHudNoCursorPixels.AsSpan().CopyTo(framebuffer.Pixels);

        if (!string.IsNullOrEmpty(ambushText))
        {
            PresentInitialFieldRestAmbush(framebuffer, bufs, isCountdown, openedFromHudBar, bannerHoursBefore, ambushText);
            return;
        }

        var lowHpRedraw = session.Player.Vitals.Hp <= session.Player.Vitals.MaxHp / 10;

        if (session.Player.Hud.HudPortraitDirtySerial != dirtyBefore || lowHpRedraw)
        {
            runtime.Core.CursorSave.ActiveClipBottom = ClassicFramebuffer.Height;
            renderHelper.RenderHub.HudRenderer.DrawHudPanelAndBars(framebuffer);
            renderHelper.RenderHub.SkyRenderer.ResetWeatherDrops();
        }

        ref readonly var mc = ref runtime.Modal.ModalCursor;

        if (mc.CampRestOpenCursorPos.Y < LevelClassicHudRenderer.HudTopY)
            renderHelper.RenderHub.HudRenderer.DrawCursorOverlay(bufs.DrawPage, mc.CampRestOpenCursorPos, mc.CampRestOpenCursorRegion);

        var startBanner = sim.ClockAndRest.FormatActiveRestBanner(isCountdown, sim.ClockAndRest.ActiveRestHours);
        runtime.Modal.RestState.ActiveRestBannerText = startBanner;
        renderHelper.RenderHub.HudRenderer.DrawHeldKeys(bufs.DrawPage);
        renderHelper.RenderHub.HudRenderer.DrawPartyFaces(bufs.DrawPage);
        var camTile = new Vec2i(sim.Motor.CameraPosition.X >> 7, sim.Motor.CameraPosition.Y >> 7);

        if (openedFromHudBar)
        {
            renderHelper.RenderHub.HudRenderer.DrawRestBanner(bufs.DrawPage, startBanner);
            renderHelper.RenderHub.HudRenderer.DrawHudMessage(bufs.DrawPage);
            renderHelper.RenderHub.HudRenderer.DrawEffectMessage(bufs.DrawPage, camTile);
        }
        else
        {
            renderHelper.RenderHub.HudRenderer.DrawHudMessage(bufs.DrawPage);
            renderHelper.RenderHub.HudRenderer.DrawEffectMessage(bufs.DrawPage, camTile);
            renderHelper.RenderHub.HudRenderer.DrawRestBanner(bufs.DrawPage, startBanner);
        }

        sim.Motor.Messages.StepTimers(camTile);
        LevelPlayWorldLookup.ClearRow146(bufs.DrawPage);
        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, renderHelper.ResolvePresentViewShake());
        renderHelper.RenderHub.ModernRenderer?.CommitPresentedSnapshot();

        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;
        runtime.Core.CursorFrame.BarCursorShown = false;
        sim.Simulation.StepDeferredClockMinuteTick();
        FlushPendingCampPitTick();
    }

    private void PresentInitialFieldRestAmbush(
        ClassicFramebuffer framebuffer,
        LevelPlayBuffers bufs,
        bool isCountdown,
        bool openedFromHudBar,
        int bannerHours,
        string ambushText)
    {
        ref readonly var mc = ref runtime.Modal.ModalCursor;

        if (mc.CampRestOpenCursorPos.Y < LevelClassicHudRenderer.HudTopY)
            renderHelper.RenderHub.HudRenderer.DrawCursorOverlay(bufs.DrawPage, mc.CampRestOpenCursorPos, mc.CampRestOpenCursorRegion);

        var startBanner = sim.ClockAndRest.FormatActiveRestBanner(isCountdown, bannerHours);
        runtime.Modal.RestState.ActiveRestBannerText = startBanner;
        renderHelper.RenderHub.HudRenderer.DrawHeldKeys(bufs.DrawPage);
        renderHelper.RenderHub.HudRenderer.DrawPartyFaces(bufs.DrawPage);

        if (openedFromHudBar)
        {
            renderHelper.RenderHub.HudRenderer.DrawRestBanner(bufs.DrawPage, startBanner);
            renderHelper.RenderHub.HudRenderer.DrawHudMessage(bufs.DrawPage);
        }
        else
        {
            renderHelper.RenderHub.HudRenderer.DrawHudMessage(bufs.DrawPage);
            renderHelper.RenderHub.HudRenderer.DrawRestBanner(bufs.DrawPage, startBanner);
        }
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
    }

    private void CompleteFieldRestAmbushDismiss()
    {
        sim.ClockAndRest.CancelRestKeepSubStep();
        renderHelper.RenderHub.HudRenderer.FreezePortraitRecovery = false;
        session.Player.Hud.HudPortraitDirty = true;
        runtime.Core.CursorSave.ActiveClipBottom = ClassicFramebuffer.Height;
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;
        runtime.Modal.RestState.ActiveRestBannerText = null;
        FlushPendingCampPitTick();
    }

    private void ExecuteTavernRoomRest(int maxHours, bool isCountdown, RestLegalityResult legality)
    {
        var restedHours = 0;

        for (var h = 0; h < maxHours; h++)
        {
            var res = sim.ClockAndRest.StepRestHour(legality.IsTavernRoom, legality.RoomTier, legality.IsIllegalCityRest, h > 0);

            if (HandleTavernRestInterruption(in res, restedHours))
                return;

            restedHours += res.HoursRested;

            if (res.RoomExpired || (!isCountdown && res.IsFullyRecovered))
                break;
        }

        var dream = sim.ClockAndRest.EvaluateAndArmRiaDream();

        if (dream.Triggered)
        {
            BeginTavernDreamVision(new(restedHours, 0, RestOutcomeFlags.None, null, dream, null), restedHours, isCountdown);
            return;
        }

        runtime.Core.Selection.Modal = ActivePlayModal.None;
        BeginTavernBedroomFade(restedHours, isCountdown);
    }

    private void BeginTavernDreamVision(RestHoursResult res, int restedHours, bool isCountdown)
    {
        runtime.Core.Selection.Modal = ActivePlayModal.None;
        runtime.Core.Selection.PendingCampPitTick = false;
        ref var rest = ref runtime.Modal.RestState;
        rest.PendingTavernRestHours = restedHours;
        rest.PendingTavernRestIsCountdown = isCountdown;

        if (renderHelper.MenuHost.IsModernUiActive)
        {
            rest.PendingTavernRestStepsRemaining = 1;
            runtime.Core.CursorSave.HasSavedSubscreenRestore = false;
            transitions.StartVisionFade(VisionRequest.FromRestDream(res), 0, ClassicPaletteFade.DefaultFadeOutSteps, 0);
            return;
        }

        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;

        if (runtime.Core.CursorFrame.HasRenderedWorldFrame)
            bufs.WorldHudNoCursorPixels.AsSpan().CopyTo(framebuffer.Pixels);

        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);

        if (res.Dream.FirstDreamTextId <= 0)
        {
            framebuffer.Pixels.CopyTo(bufs.SavedSubscreenRestorePixels);
            runtime.Core.CursorSave.HasSavedSubscreenRestore = true;
        }
        else runtime.Core.CursorSave.HasSavedSubscreenRestore = false;

        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;
        runtime.Core.CursorFrame.BarCursorShown = false;
        var openedFromHudBar = runtime.Core.Selection.PendingCampFromHudBar;
        runtime.Core.Selection.PendingCampFromHudBar = false;
        rest.PendingTavernRestStepsRemaining = openedFromHudBar ? 2 : 3;

        if (rest.PendingTavernRestStepsRemaining == 2)
            sim.Motor.Physics.SetFlag(PlayerPhysicsFlags.HasSteppedPhysics, true);
        transitions.StartVisionFade(
            VisionRequest.FromRestDream(res),
            ClassicPaletteFade.ReadPaletteLeadRetraces,
            ClassicPaletteFade.DefaultFadeOutSteps,
            ClassicPaletteFade.FastFadeRetraces);
    }

    private bool HandleTavernRestInterruption(in RestHoursResult res, int restedHours)
    {
        if (res.InterruptedByGuard)
        {
            runtime.Core.Selection.Modal = ActivePlayModal.None;
            FlushNonFieldRestCampExit();
            sim.Ai.AlertCityGuards();
            sim.Motor.ShowMessage(string.IsNullOrEmpty(res.Message) ? "Halt! Loitering is forbidden!" : res.Message, 75);
            return true;
        }

        if (res.InterruptedByEncounter)
        {
            runtime.Core.Selection.Modal = ActivePlayModal.None;
            FlushNonFieldRestCampExit();

            if (res.Encounter is { } enc)
                sim.Ai.StartQuestEncounter(enc.Count, enc.CreatureType, enc.Level);
            else sim.Ai.TryRollRestAmbush();

            sim.Motor.ShowMessage($"Ambush! Your rest is interrupted after {restedHours} hours!", 70);
            return true;
        }

        if (res.InterruptedByDeath)
        {
            runtime.Core.Selection.Modal = ActivePlayModal.None;
            FlushNonFieldRestCampExit();
            sim.Motor.ShowMessage(string.IsNullOrEmpty(res.Message) ? "You succumbed during your rest." : res.Message, 70);
            return true;
        }

        return false;
    }

    private void BeginTavernBedroomFade(int restedHours, bool isCountdown)
    {
        FlushNonFieldRestCampExit();
        ref var rest = ref runtime.Modal.RestState;
        rest.PendingTavernRestHours = restedHours;
        rest.PendingTavernRestIsCountdown = isCountdown;

        if (renderHelper.MenuHost.IsModernUiActive)
        {
            sim.ClockAndRest.PlaceDreamSpawn();
            session.Player.Hud.HudPortraitDirty = true;
            runtime.Buffers.Fade.Reset();
            rest.PendingTavernRestStepsRemaining = 1;
            runtime.Core.Timing.FrameAccumulatorSeconds = LevelSimulation.SecondsPerGameFrame;
            return;
        }

        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;

        if (runtime.Core.CursorFrame.HasRenderedWorldFrame)
            bufs.WorldHudNoCursorPixels.AsSpan().CopyTo(framebuffer.Pixels);

        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;
        runtime.Core.CursorFrame.BarCursorShown = false;

        var openedFromHudBar = runtime.Core.Selection.PendingCampFromHudBar;
        runtime.Core.Selection.PendingCampFromHudBar = false;
        rest.PendingTavernRestStepsRemaining = openedFromHudBar ? 2 : 3;

        bufs.Fade.StartFadeOut(
            CompleteTavernBedroomFadeOut,
            ClassicPaletteFade.DefaultFadeOutSteps,
            ClassicPaletteFade.FastFadeRetraces);
    }

    private void CompleteTavernBedroomFadeOut()
    {
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;
        framebuffer.Clear(0);
        bufs.WorldHudNoCursorPixels.AsSpan().Clear();
        sim.ClockAndRest.PlaceDreamSpawn();

        if (runtime.Modal.RestState.PendingTavernRestStepsRemaining == 2)
            sim.Motor.Physics.SetFlag(PlayerPhysicsFlags.HasSteppedPhysics, true);

        if (renderHelper.MenuHost.Assets.WorldPalette != null)
            framebuffer.SetPalette(renderHelper.MenuHost.Assets.WorldPalette);

        bufs.Fade.StartFadeIn(
            steps: 1,
            retracesPerStep: ClassicPaletteFade.FastFadeRetraces,
            onComplete: () =>
            {
                framebuffer.SetPaletteRgb6(bufs.DrawPage.PaletteRgb6);
                framebuffer.Clear(0);
                session.Player.Hud.HudPortraitDirty = true;
                renderHelper.RenderHub.HudRenderer.DrawHudPanelAndBars(framebuffer);
                renderHelper.RenderHub.SkyRenderer.ResetWeatherDrops();
                ref readonly var mc = ref runtime.Modal.ModalCursor;

                if (mc.CampRestOpenCursorPos.Y < LevelClassicHudRenderer.HudTopY)
                    renderHelper.RenderHub.HudRenderer.DrawCursorOverlay(framebuffer, mc.CampRestOpenCursorPos, mc.CampRestOpenCursorRegion);

                framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
                runtime.Core.CursorFrame.HasRenderedWorldFrame = true;

                if (!renderHelper.MenuHost.IsModernUiActive)
                    runtime.Core.ModernHold.HoldOpaqueVramUntilNextTick = true;
            });
    }

    private void RestorePreCampRefusalViewportCursor(Vec2i openCursorPos, int openCursorRegion)
    {
        if (renderHelper.MenuHost.IsModernUiActive
            || runtime.Core.CursorFrame.LastTickSuppressViewportCursor
            || openCursorPos.Y >= LevelClassicHudRenderer.HudTopY)
        {
            return;
        }

        var framebuffer = renderHelper.MenuHost.Screen;
        renderHelper.RenderHub.HudRenderer.DrawCursorOverlay(framebuffer, openCursorPos, openCursorRegion);
        framebuffer.Pixels.CopyTo(runtime.Buffers.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;
    }

    private void FlushNonFieldRestCampExit()
    {
        sim.Motor.Messages.StepTimers(new(sim.Motor.CameraPosition.X >> 7, sim.Motor.CameraPosition.Y >> 7));
        FlushPendingCampPitTick();
    }

    private void SyncInitialRestSkyPalette(ClassicFramebuffer framebuffer, ClassicFramebuffer drawPage)
    {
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
        drawPage.SetPaletteRgb6(framebuffer.PaletteRgb6);
    }

    private void FlushPendingCampPitTick()
    {
        if (!runtime.Core.Selection.PendingCampPitTick)
            return;

        runtime.Core.Selection.PendingCampPitTick = false;
        session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame);
    }
}
