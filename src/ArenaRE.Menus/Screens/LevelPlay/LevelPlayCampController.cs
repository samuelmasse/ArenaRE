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
            var reason = string.IsNullOrWhiteSpace(legality.BlockReason) ? "You can't camp here." : legality.BlockReason;
            messageBox.OpenMessageBox(reason, PlayMessageBoxOptions.FontA(LevelClassicHudRenderer.HudTopY, null));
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
    public void ModernCancelCamp() => runtime.Core.Selection.Modal = ActivePlayModal.None;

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
            messageBox.DissolveCampMenuOut(null);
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
            return;
        }

        var edit = runtime.ModalBuffers.CampHoursEdit;
        var res = edit.PollKeyboard(renderHelper.MenuHost.Keyboard);

        if (res == ClassicLineEditResult.Cancelled)
        {
            runtime.Core.Selection.Modal = ActivePlayModal.None;
            return;
        }

        if (res != ClassicLineEditResult.Submitted)
            return;

        var raw = edit.Text;

        if (string.IsNullOrEmpty(raw))
        {
            runtime.Core.Selection.Modal = ActivePlayModal.None;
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
            var noNeed = renderHelper.Content.Catalog.Tables.Domains.UiScreens.PlayUi.Hud.RestNoNeedMessage;
            messageBox.OpenMessageBox(noNeed, PlayMessageBoxOptions.FontA(LevelClassicHudRenderer.HudTopY, null));
            return;
        }

        ExecuteRestHours(neededHours, isCountdown: false);
    }

    private void ExecuteRestHours(int maxHours, bool isCountdown)
    {
        var legality = sim.ClockAndRest.EvaluateRestLegality();

        if (!legality.CanRest && !legality.IsIllegalCityRest)
        {
            runtime.Core.Selection.Modal = ActivePlayModal.None;
            messageBox.OpenMessageBox(legality.BlockReason, PlayMessageBoxOptions.FontA(LevelClassicHudRenderer.HudTopY, null));
            return;
        }

        if (legality.IsIllegalCityRest)
        {
            runtime.Core.Selection.Modal = ActivePlayModal.None;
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
        var dirtyBefore = session.Player.Hud.HudPortraitDirtySerial;
        sim.Ai.ClearAllActorsForRest();
        sim.ClockAndRest.StartFieldRest(maxHours, isCountdown);
        renderHelper.RenderHub.HudRenderer.FreezePortraitRecovery = true;
        runtime.Modal.RestState.ActiveFieldRestInterruptRequested = false;
        runtime.Core.Selection.Modal = ActivePlayModal.None;
        runtime.Core.Timing.FrameAccumulatorSeconds = 0.0;

        if (!isCountdown)
        {
            sim.ClockAndRest.StepCamp20MinSlice(
                isCountdownMode: false,
                onEncounterTriggered: enc => sim.Ai.StartQuestEncounter(enc.Count, enc.CreatureType, enc.Level));
        }

        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;
        bufs.WorldHudNoCursorPixels.AsSpan().CopyTo(framebuffer.Pixels);

        if (session.Player.Hud.HudPortraitDirtySerial != dirtyBefore
            || session.Player.Vitals.Hp <= session.Player.Vitals.MaxHp / 10)
            renderHelper.RenderHub.HudRenderer.DrawHudPanelAndBars(framebuffer);

        ref readonly var mc = ref runtime.Modal.ModalCursor;

        if (mc.CampRestOpenCursorPos.Y < LevelClassicHudRenderer.HudTopY)
            renderHelper.RenderHub.HudRenderer.DrawCursorOverlay(bufs.DrawPage, mc.CampRestOpenCursorPos, mc.CampRestOpenCursorRegion);

        var startBanner = sim.ClockAndRest.FormatActiveRestBanner(isCountdown, sim.ClockAndRest.ActiveRestHours);
        runtime.Modal.RestState.ActiveRestBannerText = startBanner;
        renderHelper.RenderHub.HudRenderer.DrawRestBanner(bufs.DrawPage, startBanner);
        var camTile = new Vec2i(sim.Motor.CameraPosition.X >> 7, sim.Motor.CameraPosition.Y >> 7);
        renderHelper.RenderHub.HudRenderer.DrawEffectMessage(bufs.DrawPage, camTile);
        sim.Motor.Messages.StepTimers(camTile);
        LevelPlayWorldLookup.ClearRow146(bufs.DrawPage);
        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, renderHelper.ResolvePresentViewShake());

        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;
    }

    private void ExecuteTavernRoomRest(int maxHours, bool isCountdown, RestLegalityResult legality)
    {
        var restedHours = 0;

        for (var h = 0; h < maxHours; h++)
        {
            var res = sim.ClockAndRest.StepRestHour(legality.IsTavernRoom, legality.RoomTier, legality.IsIllegalCityRest);

            if (HandleTavernRestInterruption(in res, restedHours))
                return;

            restedHours++;

            if (res.TriggerRiaDream)
            {
                runtime.Core.Selection.Modal = ActivePlayModal.None;
                transitions.StartVisionFade(VisionRequest.FromRestDream(res), 0, ClassicPaletteFade.DefaultFadeInSteps, 0);
                return;
            }

            if (res.RoomExpired || (!isCountdown && res.IsFullyRecovered))
                break;
        }

        runtime.Core.Selection.Modal = ActivePlayModal.None;
        BeginTavernBedroomFade(restedHours, isCountdown);
    }

    private bool HandleTavernRestInterruption(in RestHoursResult res, int restedHours)
    {
        if (res.InterruptedByGuard)
        {
            runtime.Core.Selection.Modal = ActivePlayModal.None;
            sim.Ai.AlertCityGuards();
            sim.Motor.ShowMessage(string.IsNullOrEmpty(res.Message) ? "Halt! Loitering is forbidden!" : res.Message, 75);
            return true;
        }

        if (res.InterruptedByEncounter)
        {
            runtime.Core.Selection.Modal = ActivePlayModal.None;

            if (res.Encounter is { } enc)
                sim.Ai.StartQuestEncounter(enc.Count, enc.CreatureType, enc.Level);
            else sim.Ai.TryRollRestAmbush();

            sim.Motor.ShowMessage($"Ambush! Your rest is interrupted after {restedHours} hours!", 70);
            return true;
        }

        if (res.InterruptedByDeath)
        {
            runtime.Core.Selection.Modal = ActivePlayModal.None;
            sim.Motor.ShowMessage(string.IsNullOrEmpty(res.Message) ? "You succumbed during your rest." : res.Message, 70);
            return true;
        }

        return false;
    }

    private void BeginTavernBedroomFade(int restedHours, bool isCountdown)
    {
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

        rest.PendingTavernRestStepsRemaining = 3;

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
                framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
                runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
            });
    }
}
