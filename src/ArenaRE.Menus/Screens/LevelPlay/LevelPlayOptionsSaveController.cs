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

    /// <summary>Resumes live gameplay from the Escape menu for Modern UI.</summary>
    public void ModernResume() => runtime.Core.Selection.Modal = ActivePlayModal.None;

    /// <summary>Opens the Save Game screen directly from Modern Escape menu.</summary>
    public void ModernOpenSave()
    {
        PrepareOptionsBackdropForLoadSave(renderHelper.RenderHub.Input.CursorPosition);
        OpenSaveFlow();
    }

    /// <summary>Opens the Load Game screen directly from Modern Escape menu with Save-tab switching enabled.</summary>
    public void ModernOpenLoad()
    {
        PrepareOptionsBackdropForLoadSave(renderHelper.RenderHub.Input.CursorPosition);
        OpenLoadSaveFlow(LoadSaveMode.Load);
    }

    /// <summary>Returns to the Title Menu for a new game from Modern Escape menu.</summary>
    public void ModernNewGame() => transitions.FadeToTitleMenu();

    /// <summary>Opens the Quit Confirmation dialog from Modern Escape menu.</summary>
    public void ModernRequestQuit() => renderHelper.OpenModal(ActivePlayModal.QuitConfirm);

    /// <summary>Confirms or cancels exiting to desktop from Modern Quit Confirmation.</summary>
    public void ModernConfirmQuit(bool quit)
    {
        if (quit)
            renderHelper.FadeTo(screen.Close, ClassicPaletteFade.DefaultFadeInSteps, 0);
        else renderHelper.OpenModal(ActivePlayModal.Options);
    }

    /// <summary>Steps SFX volume by <paramref name="delta"/> and plays the classic swish preview.</summary>
    public void ModernAdjustSfx(int delta)
    {
        audio.AdjustSfxVolume(delta);
        audio.PlaySfx("SWISH.VOC", 0.85f, 0f);
    }

    /// <summary>Steps music volume by <paramref name="delta"/>.</summary>
    public void ModernAdjustMusic(int delta) => audio.AdjustMusicVolume(delta);

    /// <summary>Sets 3D view detail rings and syncs classic detail audio parameter.</summary>
    public void ModernSetDetailRings(int rings)
    {
        renderHelper.RenderHub.Renderer3D.DetailRings = Math.Clamp(
            rings, LevelClassic3DRenderer.MinDetailRings, LevelClassic3DRenderer.MaxDetailRings);
        audio.SetDetailLevel(renderHelper.ComputeAudioDetailLevelPercent());
    }

    /// <summary>Polls button clicks, sliders, and hotkeys on the <c>OP.IMG</c> Options modal.</summary>
    public void UpdateOptionsModal()
    {
        var menuHost = renderHelper.MenuHost;
        var keyboard = menuHost.Keyboard;
        var mouse = menuHost.Mouse;
        var cursor = renderHelper.RenderHub.Input.CursorPosition;
        var clicked = menuHost.CanAcceptRawClick && mouse.IsMainPressed();
        var rightClicked = menuHost.CanAcceptRawClick && mouse.IsSecondaryPressed();

        if ((clicked || rightClicked) && AppMenuHost.ContainsInclusive(LevelPlayModalLayout.OptResumeRect, cursor))
        {
            ResumeFromOptionsPanel();
            return;
        }

        if (keyboard.IsKeyPressed(Keys.N)
            || (clicked && AppMenuHost.ContainsInclusive(LevelPlayModalLayout.OptNewRect, cursor)))
        {
            if (!menuHost.IsModernUiActive)
                ResumeFromOptionsPanel();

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
            OpenQuitConfirmModal(cursor);
            return;
        }

        UpdateOptionsSlidersAndAudio(clicked, menuHost.CanAcceptRawClick && mouse.IsMainDown(), cursor);
    }

    /// <summary>Polls Yes/No confirmation on the Exit to DOS modal.</summary>
    public void UpdateQuitConfirmModal()
    {
        var menuHost = renderHelper.MenuHost;
        var controls = menuHost.Controls;
        var mouse = menuHost.Mouse;
        var cursor = renderHelper.RenderHub.Input.CursorPosition;
        var clicked = menuHost.CanAcceptRawClick && mouse.IsMainPressed();
        var rightClicked = menuHost.CanAcceptRawClick && mouse.IsSecondaryPressed();
        var rects = renderHelper.ModalRenderer.Hits.QuitConfirmRects;

        if (controls.MenuYes.WasPressed
            || controls.MenuConfirm.WasPressed
            || (clicked && rects.Length >= 1 && AppMenuHost.ContainsInclusive(rects[0], cursor)))
        {
            renderHelper.FadeTo(screen.Close, ClassicPaletteFade.DefaultFadeInSteps, 0);
            return;
        }

        if (controls.MenuNo.WasPressed
            || controls.MenuCancel.WasPressed
            || rightClicked
            || (clicked && rects.Length >= 2 && AppMenuHost.ContainsInclusive(rects[1], cursor)))
        {
            var cancelCursor = cursor;

            if (!menuHost.IsModernUiActive && rects.Length >= 2)
            {
                cancelCursor = ClassicUiBoxHelper.ClampOrWarpMenuCursor(
                    cursor, runtime.Modal.ModalCursor.QuitConfirmOpenCursorPos, rects[0], rects[^1]);

                if (cancelCursor != cursor)
                    renderHelper.RenderHub.Input.SetPendingCursorOverride(cancelCursor, cursor);
            }

            TransitionOptionsSubmodal(ActivePlayModal.QuitConfirm, ActivePlayModal.Options, cancelCursor);
        }
    }

    private void OpenQuitConfirmModal(Vec2i cursor)
    {
        renderHelper.Session.State.Flags.PendingUnconsumedKeyInBuffer = false;
        renderHelper.RenderHub.Input.ResetTransientState();
        runtime.Modal.ModalCursor.QuitConfirmOpenCursorPos = cursor;
        runtime.Core.Selection.Modal = ActivePlayModal.QuitConfirm;
        renderHelper.MenuHost.Dissolve.Cancel();
    }

    private void TransitionOptionsSubmodal(ActivePlayModal fromModal, ActivePlayModal toModal, Vec2i cursor)
    {
        var menuHost = renderHelper.MenuHost;
        renderHelper.Session.State.Flags.PendingUnconsumedKeyInBuffer = false;
        renderHelper.RenderHub.Input.ResetTransientState();
        runtime.Core.Selection.Modal = toModal;
        var skipDissolve = menuHost.IsModernUiActive
            || (renderHelper.Session.State.Flags.PendingFlags & 0x0002) != 0;

        if (skipDissolve)
        {
            menuHost.Dissolve.Cancel();
            return;
        }

        var framebuffer = menuHost.Screen;
        var bufs = runtime.Buffers;
        var mb = runtime.ModalBuffers;
        RenderOptionsSubmodalSnapshot(framebuffer, fromModal, cursor, true);
        framebuffer.Pixels.CopyTo(bufs.ModalDissolveFromPixels);
        RenderOptionsSubmodalSnapshot(framebuffer, toModal, cursor, false);
        framebuffer.Pixels.CopyTo(mb.ModalBoxPixels);
        runtime.Modal.DissolveFlags.ModalDissolvingOut = false;
        runtime.Core.CursorSave.AwaitingModalMouseRelease = menuHost.Mouse.IsMainDown() || menuHost.Mouse.IsSecondaryDown();
        menuHost.Dissolve.Start(bufs.ModalDissolveFromPixels, mb.ModalBoxPixels);
    }

    private void RenderOptionsSubmodalSnapshot(
        ClassicFramebuffer framebuffer,
        ActivePlayModal modal,
        Vec2i cursor,
        bool drawCursor)
    {
        if (runtime.Core.CursorFrame.HasRenderedWorldFrame)
            runtime.Buffers.WorldHudNoCursorPixels.AsSpan().CopyTo(framebuffer.Pixels);

        var openCursor = modal == ActivePlayModal.QuitConfirm
            ? runtime.Modal.ModalCursor.QuitConfirmOpenCursorPos
            : cursor;
        var ctx = new PlayModalRenderContext(
            modal, -1, 0, 0, cursor, renderHelper.RenderHub.Renderer3D.PendingDetailRings, drawCursor, null);
        var edit = new PlayModalEditContext(null, null, runtime.ModalBuffers.CampHoursEdit, null, openCursor);
        renderHelper.ModalRenderer.Render(in ctx, in edit);
    }

    private void UpdateOptionsSlidersAndAudio(bool clicked, bool held, Vec2i cursor)
    {
        if (clicked && AppMenuHost.ContainsInclusive(LevelPlayModalLayout.OptSoundUpRect, cursor))
            audio.AdjustSfxVolume(1);
        else if (clicked && AppMenuHost.ContainsInclusive(LevelPlayModalLayout.OptSoundDnRect, cursor))
            audio.AdjustSfxVolume(-1);
        else if (clicked && AppMenuHost.ContainsInclusive(LevelPlayModalLayout.OptMusicUpRect, cursor))
            audio.AdjustMusicVolume(1);
        else if (clicked && AppMenuHost.ContainsInclusive(LevelPlayModalLayout.OptMusicDnRect, cursor))
            audio.AdjustMusicVolume(-1);
        else if ((clicked || held) && AppMenuHost.ContainsInclusive(LevelPlayModalLayout.OptDetailRect, cursor))
        {
            var rings = Math.Clamp(
                ((cursor.X - 203) / 5) + LevelClassic3DRenderer.MinDetailRings,
                LevelClassic3DRenderer.MinDetailRings,
                LevelClassic3DRenderer.MaxDetailRings);
            renderHelper.RenderHub.Renderer3D.PendingDetailRings = rings;
            audio.SetDetailLevel(renderHelper.ComputeAudioDetailLevelPercent());
        }
    }

    private void ResumeFromOptionsPanel()
    {
        var framebuffer = renderHelper.MenuHost.Screen;
        var render = renderHelper.RenderHub;
        ref readonly var mc = ref runtime.Modal.ModalCursor;

        if (runtime.Core.CursorFrame.HasRenderedWorldFrame)
            runtime.Buffers.WorldHudNoCursorPixels.AsSpan().CopyTo(framebuffer.Pixels);

        var ctx = new PlayModalRenderContext(
            ActivePlayModal.Options,
            -1,
            0,
            0,
            mc.ModalOpenCursorPos,
            render.Renderer3D.PendingDetailRings,
            false,
            null);
        var edit = new PlayModalEditContext(null, null, runtime.ModalBuffers.CampHoursEdit, null, mc.ModalOpenCursorPos);
        renderHelper.ModalRenderer.Render(in ctx, in edit);
        renderHelper.RenderHudOverlaysPreservingWeapon(
            framebuffer,
            mc.ModalOpenCursorPos,
            true,
            mc.ModalOpenCursorRegion,
            HudRenderOptions.OverlaysOnly with { DrawHudMessage = false });
        renderHelper.StepHudMessageTimer();
        LevelPlayWorldLookup.ClearRow146(framebuffer);
        render.Renderer3D.CommitPendingDetailRings();

        if (!runtime.Core.CursorFrame.LastTickSuppressViewportCursor
            && mc.ModalOpenCursorPos.Y < LevelClassicHudRenderer.HudTopY)
        {
            render.HudRenderer.DrawCursorOverlay(framebuffer, mc.ModalOpenCursorPos, mc.ModalOpenCursorRegion);
        }

        framebuffer.Pixels.CopyTo(runtime.Buffers.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;
        runtime.Core.ModernHold.HoldOpaqueVramUntilNextTick = true;
        runtime.Core.Selection.Modal = ActivePlayModal.None;
        render.Input.ResetTransientState();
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
            renderHelper.RenderHub.Renderer3D.PendingDetailRings,
            false,
            null);
        var edit = new PlayModalEditContext(null, null, runtime.ModalBuffers.CampHoursEdit, null, cursor);
        renderHelper.ModalRenderer.Render(in ctx, in edit);
        transitions.SetLoadSaveBannerFullScreen(runtime.Core.CursorSave.ActiveClipBottom >= ClassicFramebuffer.Height);
        ref readonly var mc = ref runtime.Modal.ModalCursor;
        var resumeCursor = !runtime.Core.CursorFrame.LastTickSuppressViewportCursor
            && mc.ModalOpenCursorPos.Y < LevelClassicHudRenderer.HudTopY
            ? (mc.ModalOpenCursorPos, mc.ModalOpenCursorRegion)
            : ((Vec2i Pos, int Region)?)null;
        transitions.SetLoadSaveResumeCursor(resumeCursor);
        transitions.SyncLoadSaveCarriedEditBlink();
        runtime.Core.Selection.Modal = ActivePlayModal.None;
    }

    private void OpenSaveFlow() => OpenLoadSaveFlow(LoadSaveMode.Save);

    private void OpenLoadSaveFlow(LoadSaveMode mode)
    {
        var framebuffer = renderHelper.MenuHost.Screen;
        byte[] shotPixels = runtime.Core.CursorFrame.HasRenderedWorldFrame
            ? [.. runtime.Buffers.WorldHudNoCursorPixels]
            : [.. framebuffer.Pixels];
        byte[] shotPal = [.. framebuffer.PaletteRgb6];

        bool OnSave(int slotIdx, string label) => saveHelper.WriteSlotFromSnapshot(slotIdx, label, shotPixels, shotPal);

        if (mode == LoadSaveMode.Save)
            transitions.OpenSaveScreen(OnSave);
        else transitions.OpenLoadSaveScreen(mode, OnSave);
    }
}
