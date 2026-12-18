namespace ArenaRE;

/// <summary>Routes modal pixel dissolves and active gameplay modal input to their dedicated controllers.</summary>
[Level]
public class LevelPlayModalDispatcher(
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper,
    LevelPlayMessageBoxController messageBox,
    LevelPlayOptionsSaveController optionsSave,
    LevelPlayCampController camp,
    LevelPlayPalaceController palace,
    LevelPlayPickerModalController pickerModal,
    LevelPlayRiddleController riddleController)
{
    /// <summary>Steps an active modal dissolve and drains level sounds.</summary>
    public void StepDissolve(double delta)
    {
        messageBox.UpdateModalDissolve(delta);
        riddleController.DrainLevelSounds();
    }

    /// <summary>Polls cursor tracking, mouse-release gating, and active modal input, then drains level sounds.</summary>
    public void StepActiveModal()
    {
        renderHelper.RenderHub.Input.Poll(allowWorldInput: false);
        var mouse = renderHelper.MenuHost.Mouse;
        ref var cs = ref runtime.Core.CursorSave;

        if (cs.AwaitingModalMouseRelease && !mouse.IsMainDown() && !mouse.IsSecondaryDown())
            cs.AwaitingModalMouseRelease = false;

        if (!renderHelper.MenuHost.IsOverlayCapturingInput)
            DispatchModalInput();

        riddleController.DrainLevelSounds();
    }

    private void DispatchModalInput()
    {
        switch (runtime.Core.Selection.Modal)
        {
            case ActivePlayModal.Options:
                optionsSave.UpdateOptionsModal();
                break;
            case ActivePlayModal.QuitConfirm:
                optionsSave.UpdateQuitConfirmModal();
                break;
            case ActivePlayModal.CampRest:
                camp.UpdateCampModal();
                break;
            case ActivePlayModal.CampHoursPrompt:
                camp.UpdateCampHoursPromptModal();
                break;
            case ActivePlayModal.LootWindow:
                pickerModal.UpdateLootModal();
                break;
            case ActivePlayModal.SpellPicker:
                pickerModal.UpdateSpellPickerModal();
                break;
            case ActivePlayModal.UseItemPicker:
                pickerModal.UpdateUseItemModal();
                break;
            case ActivePlayModal.RiddlePrompt:
                riddleController.UpdateRiddlePromptModal();
                break;
            case ActivePlayModal.MessageBox:
                messageBox.UpdateMessageBoxInput();
                break;
            case ActivePlayModal.MainQuestPrompt:
                palace.UpdateMainQuestPromptModal();
                break;
            case ActivePlayModal.DeathScreen:
                UpdateDeathScreenModal();
                break;
            case ActivePlayModal.StatusDetail:
                UpdateStatusDetailModal();
                break;
            default:
                UpdateFallbackDismissModal();
                break;
        }
    }

    private void UpdateDeathScreenModal()
    {
        var keyboard = renderHelper.MenuHost.Keyboard;
        var mouse = renderHelper.MenuHost.Mouse;

        if (keyboard.IsKeyPressed(Keys.Enter)
            || keyboard.IsKeyPressed(Keys.Space)
            || keyboard.IsKeyPressed(Keys.Escape)
            || (renderHelper.MenuHost.CanAcceptRawClick && mouse.IsMainPressed()))
        {
            optionsSave.FadeToDefeatEnding();
        }
    }

    private void UpdateStatusDetailModal()
    {
        if (!IsAnyDismissPressed())
            return;

        var render = renderHelper.RenderHub;
        var framebuffer = renderHelper.MenuHost.Screen;
        render.HudRenderer.RenderHud(
            framebuffer,
            render.Input.CursorPosition,
            true,
            render.Input.ActiveCursorRegion,
            HudRenderOptions.OverlaysOnly);
        framebuffer.Pixels.CopyTo(runtime.Buffers.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;
        runtime.Core.Selection.Modal = ActivePlayModal.None;
        render.Input.ResetTransientState();
    }

    private void UpdateFallbackDismissModal()
    {
        if (!IsAnyDismissPressed())
            return;

        runtime.Core.Selection.Modal = ActivePlayModal.None;
        renderHelper.RenderHub.Input.ResetTransientState();
    }

    private bool IsAnyDismissPressed()
    {
        var menuHost = renderHelper.MenuHost;
        var keyboard = menuHost.Keyboard;
        var mouse = menuHost.Mouse;
        var mouseClicked = menuHost.CanAcceptRawClick && (mouse.IsMainPressed() || mouse.IsSecondaryPressed());
        return keyboard.IsKeyPressed(Keys.Escape)
            || keyboard.IsKeyPressed(Keys.Space)
            || keyboard.IsKeyPressed(Keys.Enter)
            || mouseClicked;
    }
}
