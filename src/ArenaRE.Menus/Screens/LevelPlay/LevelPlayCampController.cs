namespace ArenaRE;

/// <summary>Handles the Camp Options stacked menu, Camp Hours numeric prompt, and rest dispatch.</summary>
[Level]
public class LevelPlayCampController(
    LevelPlaySimulationHub sim,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper,
    LevelPlayMessageBoxController messageBox,
    LevelPlayFieldRestStarter fieldRestStarter,
    LevelPlayTavernRestStarter tavernRestStarter)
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
        fieldRestStarter.FlushNonFieldRestCampExit();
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
            messageBox.DissolveCampMenuOut(fieldRestStarter.FlushNonFieldRestCampExit);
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
            fieldRestStarter.FlushNonFieldRestCampExit();
            return;
        }

        var edit = runtime.ModalBuffers.CampHoursEdit;
        var res = edit.PollKeyboard(renderHelper.MenuHost.Keyboard);

        if (res == ClassicLineEditResult.Cancelled)
        {
            runtime.Core.Selection.Modal = ActivePlayModal.None;
            fieldRestStarter.FlushNonFieldRestCampExit();
            return;
        }

        if (res != ClassicLineEditResult.Submitted)
            return;

        var raw = edit.Text;

        if (string.IsNullOrEmpty(raw))
        {
            runtime.Core.Selection.Modal = ActivePlayModal.None;
            fieldRestStarter.FlushNonFieldRestCampExit();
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
            fieldRestStarter.FlushNonFieldRestCampExit();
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
            fieldRestStarter.FlushNonFieldRestCampExit();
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
            fieldRestStarter.FlushNonFieldRestCampExit();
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
            fieldRestStarter.FlushNonFieldRestCampExit();
            messageBox.OpenMessageBox(legality.BlockReason, PlayMessageBoxOptions.FontA(LevelClassicHudRenderer.HudTopY, null));
            return;
        }

        if (legality.IsIllegalCityRest)
        {
            runtime.Core.Selection.Modal = ActivePlayModal.None;
            fieldRestStarter.FlushNonFieldRestCampExit();
            sim.Ai.AlertCityGuards();
            sim.Motor.ShowMessage("Halt! Loitering is forbidden!", 75);
            return;
        }

        if (!legality.IsTavernRoom)
        {
            fieldRestStarter.StartRealTimeFieldRest(maxHours, isCountdown);
            return;
        }

        tavernRestStarter.ExecuteTavernRoomRest(maxHours, isCountdown, legality);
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
}
