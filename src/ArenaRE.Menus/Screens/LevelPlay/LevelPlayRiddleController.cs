namespace ArenaRE;

/// <summary>Drives inline dungeon riddle prompts and finishes the suspended gameplay tick upon submission.</summary>
[Level]
public class LevelPlayRiddleController(
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper,
    LevelPlayAudioController audioController,
    LevelPlayPostTickController postTick)
{
    /// <summary>Submits the active riddle answer immediately from Modern UI.</summary>
    public void ModernSubmit()
    {
        if (runtime.Modal.ModalCursor.ActiveRiddle.HasValue)
            SubmitRiddleAnswer(ref runtime.Modal.ModalCursor, runtime.ModalBuffers.RiddleEdit);
    }

    /// <summary>Cancels the active riddle prompt immediately from Modern UI.</summary>
    public void ModernCancel() => CancelRiddle(ref runtime.Modal.ModalCursor, runtime.ModalBuffers.RiddleEdit);

    /// <summary>Drains queued level sound effects during modal updates.</summary>
    public void DrainLevelSounds() => audioController.DrainLevelSounds();

    /// <summary>Polls inline riddle text entry and completes the suspended tick when submitted.</summary>
    public void UpdateRiddlePromptModal()
    {
        ref var mc = ref runtime.Modal.ModalCursor;
        var edit = runtime.ModalBuffers.RiddleEdit;
        var mouse = renderHelper.MenuHost.Mouse;
        var keyboard = renderHelper.MenuHost.Keyboard;

        if (!mc.ActiveRiddle.HasValue || mouse.IsSecondaryPressed())
        {
            CancelRiddle(ref mc, edit);
            return;
        }

        if (mouse.IsMainPressed() && renderHelper.MenuHost.Ui.ArenaFont != null)
        {
            edit.HandleMouseClick(
                renderHelper.MenuHost.Ui.ArenaFont,
                renderHelper.ModalRenderer.Hits.LineEditTextRect,
                renderHelper.RenderHub.Input.CursorPosition);
        }

        renderHelper.ModalRenderer.MeasureRiddleCaretSpan(edit, out var preKeyCaretX, out var preKeyCaretW);
        var res = edit.PollKeyboard(keyboard);

        if (res == ClassicLineEditResult.Cancelled)
        {
            CancelRiddle(ref mc, edit);
            return;
        }

        if (res == ClassicLineEditResult.Submitted)
        {
            SubmitRiddleAnswer(ref mc, edit);
            return;
        }

        if (!renderHelper.MenuHost.IsModernUiActive)
        {
            renderHelper.ModalRenderer.ApplyRiddleOverflowToBacking(
                mc.ActiveRiddle.Value,
                edit,
                preKeyCaretX,
                preKeyCaretW,
                runtime.Buffers.WorldHudNoCursorPixels,
                runtime.Buffers.DrawPage);
        }
    }

    private void CancelRiddle(ref PlayModalCursorState mc, ClassicLineEdit edit)
    {
        mc.ActiveRiddle = null;
        edit.Clear();
        runtime.Core.Selection.Modal = ActivePlayModal.None;
    }

    private void SubmitRiddleAnswer(ref PlayModalCursorState mc, ClassicLineEdit edit)
    {
        var riddle = mc.ActiveRiddle!.Value;
        var answer = edit.Text;
        var prePhysicsTile = mc.PendingRiddlePrePhysicsTile;
        mc.ActiveRiddle = null;
        edit.Clear();
        runtime.Core.Selection.Modal = ActivePlayModal.None;

        var render = renderHelper.RenderHub;
        var bufs = runtime.Buffers;
        var framebuffer = renderHelper.MenuHost.Screen;

        if (mc.ModalOpenCursorRegion >= 0)
            render.Input.RestoreCursorRegion(mc.ModalOpenCursorRegion);

        renderHelper.ModalRenderer.DrawRiddleAnswerText(bufs.DrawPage, riddle, answer);
        render.HudRenderer.DrawPostMenuOverlays(bufs.DrawPage, prePhysicsTile, true, true);
        render.HudRenderer.DrawHudMessage(bufs.DrawPage);
        sim.Doors.SubmitRiddleAnswer(riddle, answer);
        LevelPlayWorldLookup.ClearRow146(bufs.DrawPage);
        sim.Motor.Messages.StepTimers(prePhysicsTile);

        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, renderHelper.ResolvePresentViewShake());
        render.ModernRenderer?.CommitPresentedSnapshot();
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.CursorFrame.BarCursorShown = false;

        if (render.Input.CursorPosition.Y < LevelClassicHudRenderer.HudTopY)
            render.HudRenderer.DrawCursorOverlay(framebuffer, render.Input.CursorPosition, render.Input.ActiveCursorRegion);
        else runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;

        session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame);
        audioController.DrainLevelSounds();
        audioController.UpdateDynamicMusic();
        postTick.CheckPostTickEvents();
    }
}
