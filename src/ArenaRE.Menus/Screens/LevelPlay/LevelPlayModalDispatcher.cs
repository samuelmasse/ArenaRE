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
    /// <summary>Gets the Options and Save/Load modal controller.</summary>
    public LevelPlayOptionsSaveController OptionsSave => optionsSave;
    /// <summary>Gets the Camp and Rest modal controller.</summary>
    public LevelPlayCampController Camp => camp;
    /// <summary>Gets the Spell, Use-Item, and Loot picker modal controller.</summary>
    public LevelPlayPickerModalController Picker => pickerModal;
    /// <summary>Gets the Riddle prompt controller.</summary>
    public LevelPlayRiddleController Riddle => riddleController;
    /// <summary>Gets the Palace main-quest prompt controller.</summary>
    public LevelPlayPalaceController Palace => palace;
    /// <summary>Gets the MessageBox modal controller.</summary>
    public LevelPlayMessageBoxController MessageBox => messageBox;

    /// <summary>Steps an active modal dissolve and drains level sounds.</summary>
    public void StepDissolve(double delta)
    {
        messageBox.UpdateModalDissolve(delta);
        riddleController.DrainLevelSounds();
    }

    /// <summary>Polls cursor tracking, mouse-release gating, and active modal input, then drains level sounds.</summary>
    public void StepActiveModal(Func<Vec2i, bool> onDeferredActorClick)
    {
        renderHelper.RenderHub.Input.Poll(
            allowWorldInput: false,
            allowViewportCursor: false,
            blockMouseClicks: false,
            keyboard: renderHelper.MenuHost.Keyboard);
        var mouse = renderHelper.MenuHost.Mouse;
        ref var cs = ref runtime.Core.CursorSave;

        if (cs.AwaitingModalMouseRelease && !mouse.IsMainDown() && !mouse.IsSecondaryDown())
            cs.AwaitingModalMouseRelease = false;

        if (!renderHelper.MenuHost.IsOverlayCapturingInput)
        {
            if (renderHelper.MenuHost.Overlay.IsModernUiOwningScreen)
                DispatchModernTextEntryOnly();
            else DispatchModalInput(onDeferredActorClick);
        }

        riddleController.DrainLevelSounds();
    }

    private void DispatchModernTextEntryOnly()
    {
        if (runtime.Core.Selection.Modal == ActivePlayModal.RiddlePrompt)
            riddleController.UpdateRiddlePromptModal();
        else if (runtime.Core.Selection.Modal == ActivePlayModal.CampHoursPrompt)
            camp.UpdateCampHoursPromptModal();
    }

    private void DispatchModalInput(Func<Vec2i, bool> onDeferredActorClick)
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
            case ActivePlayModal.CampRoomHoursConfirm:
                camp.UpdateCampRoomHoursConfirmModal();
                break;
            case ActivePlayModal.LootWindow:
                pickerModal.UpdateLootModal();
                break;
            case ActivePlayModal.SpellPicker:
                pickerModal.UpdateSpellPickerModal(onDeferredActorClick);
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
        var controls = renderHelper.MenuHost.Controls;
        var mouse = renderHelper.MenuHost.Mouse;

        if (controls.MenuConfirm.WasPressed
            || controls.MenuAdvance.WasPressed
            || controls.MenuCancel.WasPressed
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
        var bufs = runtime.Buffers;
        var viewShake = renderHelper.ResolvePresentViewShake();
        var applyDeferredFog = runtime.Core.CursorSave.PendingPostSubscreenFogOverlay;
        runtime.Core.CursorSave.PendingPostSubscreenFogOverlay = false;
        var applyFog = applyDeferredFog && render.Renderer3D.DeferFogOverlayToPostPhysics && render.LightEngine.IsFogOverlayActive;

        if (viewShake != 0)
        {
            renderHelper.ModalRenderer.StatusRenderer.DrawStatusDetail(bufs.DrawPage);
            if (applyFog)
            {
                render.LightEngine.ApplyFogOverlay(bufs.DrawPage, LevelClassic3DRenderer.ViewportHeight - 1);
                render.ModernRenderer?.MarkPresentedFogOverlayApplied();
            }
            render.HudRenderer.RenderHud(
                bufs.DrawPage,
                render.Input.CursorPosition,
                true,
                render.Input.ActiveCursorRegion,
                HudRenderOptions.OverlaysOnly);
            LevelPlayWorldLookup.ClearRow146(bufs.DrawPage);
            LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, viewShake);
        }
        else
        {
            if (applyFog)
            {
                render.LightEngine.ApplyFogOverlay(framebuffer, LevelClassic3DRenderer.ViewportHeight - 1);
                render.ModernRenderer?.MarkPresentedFogOverlayApplied();
            }
            render.HudRenderer.RenderHud(
                framebuffer,
                render.Input.CursorPosition,
                true,
                render.Input.ActiveCursorRegion,
                HudRenderOptions.OverlaysOnly);
            LevelPlayWorldLookup.ClearRow146(framebuffer);
        }

        renderHelper.StepHudMessageTimer();
        renderHelper.StepEffectMessageTimer();

        if (renderHelper.MenuHost.RenderSettings.IsModern && !renderHelper.MenuHost.IsModernUiActive)
            runtime.Buffers.WorldHudNoCursorPixels.AsSpan().CopyTo(runtime.Buffers.ModalBackdropPixels);

        var viewportBytes = LevelClassicHudRenderer.HudTopY * ClassicFramebuffer.Width;
        framebuffer.Pixels[..viewportBytes].CopyTo(runtime.Buffers.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.CursorFrame.BarCursorShown = false;
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;
        runtime.Core.ModernHold.HoldModalOverlayUntilNextTick = true;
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
        var controls = menuHost.Controls;
        var mouse = menuHost.Mouse;
        var mouseClicked = menuHost.CanAcceptRawClick && (mouse.IsMainPressed() || mouse.IsSecondaryPressed());
        return controls.MenuCancel.WasPressed
            || controls.MenuAdvance.WasPressed
            || controls.MenuConfirm.WasPressed
            || mouseClicked;
    }
}
