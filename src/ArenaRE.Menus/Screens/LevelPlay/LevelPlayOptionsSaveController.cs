namespace ArenaRE;

/// <summary>Drives the <c>OP.IMG</c> Options modal, Quit Confirmation dialog, defeat ending, and live Save Game handoff.</summary>
[Level]
public class LevelPlayOptionsSaveController(
    RootScreen screen,
    AppAudio audio,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper,
    LevelPlayTransitionController transitions,
    LevelPlaySaveHelper saveHelper)
{
    /// <summary>Fades out into the player defeat ending sequence.</summary>
    public void FadeToDefeatEnding() =>
        transitions.FadeToEnding(false, ClassicPaletteFade.DefaultFadeInSteps, 0);

    /// <summary>Polls button clicks, sliders, and hotkeys on the <c>OP.IMG</c> Options modal.</summary>
    public void UpdateOptionsModal()
    {
        var keyboard = renderHelper.MenuHost.Keyboard;
        var mouse = renderHelper.MenuHost.Mouse;
        var cursor = renderHelper.RenderHub.Input.CursorPosition;
        var clicked = mouse.IsMainPressed();

        if (keyboard.IsKeyPressed(Keys.Escape)
            || mouse.IsSecondaryPressed()
            || (clicked && AppMenuHost.ContainsInclusive(LevelPlayModalLayout.OptResumeRect, cursor)))
        {
            runtime.Core.Selection.Modal = ActivePlayModal.None;
            return;
        }

        if (keyboard.IsKeyPressed(Keys.N)
            || (clicked && AppMenuHost.ContainsInclusive(LevelPlayModalLayout.OptNewRect, cursor)))
        {
            transitions.FadeToTitleMenu();
            return;
        }

        if (keyboard.IsKeyPressed(Keys.L)
            || (clicked && AppMenuHost.ContainsInclusive(LevelPlayModalLayout.OptLoadRect, cursor)))
        {
            PrepareOptionsBackdropForLoadSave(cursor);
            transitions.OpenLoadScreen(false);
            return;
        }

        if (keyboard.IsKeyPressed(Keys.S)
            || (clicked && AppMenuHost.ContainsInclusive(LevelPlayModalLayout.OptSaveRect, cursor)))
        {
            PrepareOptionsBackdropForLoadSave(cursor);
            OpenSaveFlow();
            return;
        }

        if (keyboard.IsKeyPressed(Keys.Q)
            || (clicked && AppMenuHost.ContainsInclusive(LevelPlayModalLayout.OptQuitRect, cursor)))
        {
            renderHelper.OpenModal(ActivePlayModal.QuitConfirm);
            return;
        }

        UpdateOptionsSlidersAndAudio(keyboard, clicked, mouse.IsMainDown(), cursor);
    }

    /// <summary>Polls Yes/No confirmation on the Exit to DOS modal.</summary>
    public void UpdateQuitConfirmModal()
    {
        var keyboard = renderHelper.MenuHost.Keyboard;
        var mouse = renderHelper.MenuHost.Mouse;
        var cursor = renderHelper.RenderHub.Input.CursorPosition;
        var clicked = mouse.IsMainPressed();
        var rects = renderHelper.ModalRenderer.Hits.QuitConfirmRects;

        if (keyboard.IsKeyPressed(Keys.Y)
            || keyboard.IsKeyPressed(Keys.Enter)
            || (clicked && rects.Length >= 1 && AppMenuHost.ContainsInclusive(rects[0], cursor)))
        {
            renderHelper.FadeTo(screen.Close, ClassicPaletteFade.DefaultFadeInSteps, 0);
            return;
        }

        if (keyboard.IsKeyPressed(Keys.N)
            || keyboard.IsKeyPressed(Keys.Escape)
            || mouse.IsSecondaryPressed()
            || (clicked && rects.Length >= 2 && AppMenuHost.ContainsInclusive(rects[1], cursor)))
        {
            renderHelper.OpenModal(ActivePlayModal.Options);
        }
    }

    private void UpdateOptionsSlidersAndAudio(RootKeyboard keyboard, bool clicked, bool held, Vec2i cursor)
    {
        if (clicked && AppMenuHost.ContainsInclusive(LevelPlayModalLayout.OptSoundUpRect, cursor))
        {
            audio.AdjustSfxVolume(1);
            audio.PlaySfx("SWISH.VOC", 0.85f, 0f);
        }
        else if (clicked && AppMenuHost.ContainsInclusive(LevelPlayModalLayout.OptSoundDnRect, cursor))
        {
            audio.AdjustSfxVolume(-1);
            audio.PlaySfx("SWISH.VOC", 0.85f, 0f);
        }
        else if (clicked && AppMenuHost.ContainsInclusive(LevelPlayModalLayout.OptMusicUpRect, cursor))
        {
            audio.AdjustMusicVolume(1);
        }
        else if (clicked && AppMenuHost.ContainsInclusive(LevelPlayModalLayout.OptMusicDnRect, cursor))
        {
            audio.AdjustMusicVolume(-1);
        }
        else if ((clicked || held) && AppMenuHost.ContainsInclusive(LevelPlayModalLayout.OptDetailRect, cursor))
        {
            var rings = Math.Clamp(
                ((cursor.X - 203) / 5) + LevelClassic3DRenderer.MinDetailRings,
                LevelClassic3DRenderer.MinDetailRings,
                LevelClassic3DRenderer.MaxDetailRings);
            renderHelper.RenderHub.Renderer3D.DetailRings = rings;
            renderHelper.SyncAudioDetailFromRings(audio);
        }
        else if (keyboard.IsKeyPressed(Keys.F6))
        {
            audio.ToggleMusicBackend();
        }
    }

    private void PrepareOptionsBackdropForLoadSave(Vec2i cursor)
    {
        var framebuffer = renderHelper.MenuHost.Screen;

        if (runtime.Core.CursorFrame.HasRenderedWorldFrame)
            runtime.Buffers.WorldHudNoCursorPixels.AsSpan().CopyTo(framebuffer.Pixels);

        var ctx = new PlayModalRenderContext(
            ActivePlayModal.Options,
            -1,
            0,
            0,
            cursor,
            renderHelper.RenderHub.Renderer3D.DetailRings,
            false,
            null);
        var edit = new PlayModalEditContext(null, null, runtime.ModalBuffers.CampHoursEdit, null);
        renderHelper.ModalRenderer.Render(in ctx, in edit);
        runtime.Core.Selection.Modal = ActivePlayModal.None;
    }

    private void OpenSaveFlow()
    {
        var framebuffer = renderHelper.MenuHost.Screen;
        byte[] shotPixels = runtime.Core.CursorFrame.HasRenderedWorldFrame
            ? [.. runtime.Buffers.WorldHudNoCursorPixels]
            : [.. framebuffer.Pixels];
        byte[] shotPal = [.. framebuffer.PaletteRgb6];
        transitions.OpenSaveScreen((slotIdx, label) => saveHelper.WriteSlotFromSnapshot(slotIdx, label, shotPixels, shotPal));
    }
}
