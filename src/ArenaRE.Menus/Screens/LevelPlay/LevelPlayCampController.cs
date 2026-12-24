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
    public void HandleCampAction() => HandleCampAction(false);

    /// <summary>Evaluates camp legality and opens either the Camp Options menu or a legality refusal message box.</summary>
    public void HandleCampAction(bool fromHudBar)
    {
        RefreshCampLegality();
        var legality = runtime.Modal.RestState.ActiveCampLegality!.Value;

        if (!legality.CanRest)
        {
            var openCursorPos = renderHelper.RenderHub.Input.CursorPosition;
            var openCursorRegion = renderHelper.RenderHub.Input.ActiveCursorRegion;
            var reason = string.IsNullOrWhiteSpace(legality.BlockReason) ? "You can't camp here." : legality.BlockReason;
            var clipBottom = fromHudBar ? LevelClassicHudRenderer.HudTopY : runtime.Core.CursorSave.ActiveClipBottom;
            messageBox.OpenMessageBox(
                reason,
                PlayMessageBoxOptions.FontA(
                    clipBottom,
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
                sim.Ai.ClearAllActorsForRest();
                runtime.ModalBuffers.CampHoursEdit.Reset(string.Empty, newMaxLength: 3, newDigitsOnly: false, newEscExits: false);
                runtime.ModalBuffers.CampHoursEdit.SeedCarriedBlinkCounter(1);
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

    /// <summary>Polls the tavern room remaining-hours Yes/No confirmation modal.</summary>
    public void UpdateCampRoomHoursConfirmModal()
    {
        var host = renderHelper.MenuHost;
        var controls = host.Controls;
        var keyboard = host.Keyboard;
        var mouse = host.Mouse;
        var canClick = host.CanAcceptRawClick;
        var rects = renderHelper.ModalRenderer.Hits.CampRects;
        var cursor = renderHelper.RenderHub.Input.CursorPosition;
        var clicked = canClick && mouse.IsMainPressed();

        if (keyboard.IsKeyPressed(Keys.Y)
            || keyboard.IsKeyPressed(Keys.D1)
            || controls.MenuConfirm.WasPressed
            || (clicked && rects.Length >= 1 && AppMenuHost.ContainsInclusive(rects[0], cursor)))
        {
            var offer = runtime.Modal.RestState.PendingRoomConfirmHours;
            var legality = runtime.Modal.RestState.PendingRoomConfirmLegality;
            messageBox.DissolveCampMenuOut(() => tavernRestStarter.ExecuteTavernRoomRest(offer, true, legality));
            return;
        }

        if (keyboard.IsKeyPressed(Keys.N)
            || keyboard.IsKeyPressed(Keys.D2)
            || controls.MenuCancel.WasPressed
            || (canClick && mouse.IsSecondaryPressed())
            || (clicked && rects.Length >= 2 && AppMenuHost.ContainsInclusive(rects[1], cursor)))
        {
            messageBox.DissolveCampMenuOut(DeclineCampRoomHoursConfirm);
        }
    }

    private void DeclineCampRoomHoursConfirm()
    {
        if (!renderHelper.MenuHost.IsModernUiActive)
        {
            var framebuffer = renderHelper.MenuHost.Screen;
            var render = renderHelper.RenderHub;
            var viewBytes = (LevelClassicHudRenderer.HudTopY - 1) * ClassicFramebuffer.Width;
            runtime.Buffers.DrawPage.Pixels[..viewBytes].Clear();
            framebuffer.Pixels[..viewBytes].Clear();
            runtime.Core.CursorSave.ActiveClipBottom = ClassicFramebuffer.Height;
            render.HudRenderer.DrawHudPanelAndBars(framebuffer);
            render.SkyRenderer.ResetWeatherDrops();
            renderHelper.RenderHudOverlaysPreservingWeapon(
                framebuffer, render.Input.CursorPosition, true, -1, HudRenderOptions.OverlaysOnly);
            LevelPlayWorldLookup.ClearRow146(framebuffer);
            framebuffer.Pixels.CopyTo(runtime.Buffers.WorldHudNoCursorPixels);
            runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;
            runtime.Core.ModernHold.HoldBlankViewportWithOverlaysUntilNextTick = true;
        }

        fieldRestStarter.FlushNonFieldRestCampExit();
    }

    /// <summary>Resolves the tavern room remaining-hours confirmation from Modern UI.</summary>
    public void ModernResolveRoomHoursConfirm(bool accept)
    {
        runtime.Core.Selection.Modal = ActivePlayModal.None;

        if (accept)
        {
            var offer = runtime.Modal.RestState.PendingRoomConfirmHours;
            var legality = runtime.Modal.RestState.PendingRoomConfirmLegality;
            tavernRestStarter.ExecuteTavernRoomRest(offer, true, legality);
        }
        else fieldRestStarter.FlushNonFieldRestCampExit();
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
            OpenCampMessageBox(legality.BlockReason, PlayMessageBoxOptions.FontA(LevelClassicHudRenderer.HudTopY, null));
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
            OpenCampMessageBox(noNeed, PlayMessageBoxOptions.FontA(LevelClassicHudRenderer.HudTopY, null));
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
            OpenCampMessageBox(legality.BlockReason, PlayMessageBoxOptions.FontA(LevelClassicHudRenderer.HudTopY, null));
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

        if (isCountdown && !TryConfirmTavernRoomCountdownHours(maxHours, legality))
            return;

        tavernRestStarter.ExecuteTavernRoomRest(maxHours, isCountdown, legality);
    }

    private bool TryConfirmTavernRoomCountdownHours(int requestedHours, RestLegalityResult legality)
    {
        var restMsgs = renderHelper.Content.Catalog.Tables.Domains.LevelSim.RestAndVision.RestMessages;

        if (!sim.ClockAndRest.TryLoadActiveRentedRoom(out var room, out var availHours) || availHours <= 0)
        {
            runtime.Core.Selection.Modal = ActivePlayModal.None;
            OpenCampMessageBox(restMsgs.RoomExpired, PlayMessageBoxOptions.Standard(LevelClassicHudRenderer.HudTopY, null));
            return false;
        }

        sim.ClockAndRest.TryReadPaidRoomHours(room, out var paidHours);

        if (requestedHours <= availHours && requestedHours <= paidHours)
            return true;

        var offer = requestedHours > availHours ? Math.Min(availHours, (int)paidHours) : (int)paidHours;
        var fmt = string.IsNullOrEmpty(restMsgs.RoomOnlyHoursFormat)
            ? "You only have %u remaining hours.\rRest this long?"
            : restMsgs.RoomOnlyHoursFormat;
        ref var restState = ref runtime.Modal.RestState;
        restState.PendingRoomConfirmHours = offer;
        var offerText = offer.ToString(CultureInfo.InvariantCulture);
        restState.PendingRoomConfirmPrompt = fmt
            .Replace("%d", offerText, StringComparison.Ordinal)
            .Replace("%u", offerText, StringComparison.Ordinal);
        restState.PendingRoomConfirmLegality = legality;
        renderHelper.OpenModal(ActivePlayModal.CampRoomHoursConfirm);
        return false;
    }

    private void OpenCampMessageBox(string text, PlayMessageBoxOptions options)
    {
        fieldRestStarter.FlushNonFieldRestCampExit(false);
        runtime.Modal.DissolveFlags.ModalDrawHudOnDismiss = true;
        runtime.Modal.DissolveFlags.ModalSuppressCursorOnDismiss = true;
        messageBox.OpenMessageBox(text, options);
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
