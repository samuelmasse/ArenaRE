namespace ArenaRE;

/// <summary>Presents the active dissolve, modal overlay, initial world preview, or live 3D gameplay frame.</summary>
[Level]
public class LevelPlayMainFrameRenderer(
    AppMenuHost menuHost,
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayRenderHub render,
    LevelPlayModalRenderer modalRenderer,
    LevelPlayModernPresenter modernPresenter,
    LevelPlayRuntime runtime)
{
    /// <summary>Builds the immutable modal render context from current runtime state.</summary>
    public PlayModalRenderContext BuildModalRenderContext(bool drawCursor)
    {
        ref readonly var sel = ref runtime.Core.Selection;
        var promptText = sel.Modal switch
        {
            ActivePlayModal.MainQuestPrompt => runtime.Modal.StoryState.MainQuestPrompt.ActivePromptText,
            ActivePlayModal.CampRoomHoursConfirm => runtime.Modal.RestState.PendingRoomConfirmPrompt,
            _ => null,
        };
        return new(
            sel.Modal,
            sel.ActiveLootIndex,
            sel.ListScroll,
            sel.ListSelected,
            render.Input.CursorPosition,
            render.Renderer3D.PendingDetailRings,
            drawCursor,
            promptText);
    }

    /// <summary>Builds the optional inline-edit and message-box context from current runtime state.</summary>
    public PlayModalEditContext BuildModalEditContext()
    {
        var modal = runtime.Core.Selection.Modal;
        ref readonly var mc = ref runtime.Modal.ModalCursor;
        var mb = runtime.ModalBuffers;
        return new(
            mc.ActiveRiddle,
            modal == ActivePlayModal.RiddlePrompt ? mb.RiddleEdit : null,
            modal == ActivePlayModal.CampHoursPrompt ? mb.CampHoursEdit : null,
            mc.ActiveMessageBox,
            modal == ActivePlayModal.QuitConfirm ? mc.QuitConfirmOpenCursorPos : mc.ModalOpenCursorPos,
            runtime.Modal.PalaceQuestState.IsPromptActive);
    }

    /// <summary>Presents the active dissolve, gameplay modal, or live 3D + HUD + software cursor frame.</summary>
    public void RenderMainFrame()
    {
        var framebuffer = menuHost.Screen;
        var bufs = runtime.Buffers;

        if (modernPresenter.TryRender(framebuffer, bufs, RenderInitialWorldPreview, RenderModalFrame))
            return;

        if (menuHost.Dissolve.IsActive)
        {
            menuHost.Dissolve.ApplyTo(framebuffer);
            DrawClassicRenderNoticeIfActive(framebuffer);
            menuHost.Presenter.Present(framebuffer, bufs.Fade);
            return;
        }

        if (runtime.Core.Selection.Modal != ActivePlayModal.None)
        {
            RenderModalFrame(framebuffer, bufs, drawCursor: !bufs.Fade.IsFadingOut);
            DrawClassicRenderNoticeIfActive(framebuffer);
            menuHost.Presenter.Present(framebuffer, bufs.Fade);
            return;
        }

        if (TryRenderWorldOrCachedFrame(framebuffer, bufs))
            return;

        DrawClassicRenderNoticeIfActive(framebuffer);
        DrawGameplayCursorIfVisible(framebuffer, bufs.Fade);
        menuHost.Presenter.Present(framebuffer, bufs.Fade);
    }

    private void DrawClassicRenderNoticeIfActive(ClassicFramebuffer framebuffer)
    {
        var notice = menuHost.RenderSettings.ActiveNoticeText;

        if (notice.Length > 0)
            render.HudRenderer.DrawNoticeBanner(framebuffer, notice);
    }

    private void RenderModalFrame(ClassicFramebuffer framebuffer, LevelPlayBuffers bufs, bool drawCursor)
    {
        if (runtime.Core.Selection.Modal == ActivePlayModal.MessageBox)
        {
            runtime.ModalBuffers.ModalBoxPixels.AsSpan().CopyTo(framebuffer.Pixels);
            return;
        }

        if (runtime.Core.CursorFrame.HasRenderedWorldFrame)
            bufs.WorldHudNoCursorPixels.AsSpan().CopyTo(framebuffer.Pixels);

        var ctx = BuildModalRenderContext(drawCursor);
        var edit = BuildModalEditContext();
        modalRenderer.Render(in ctx, in edit);
    }

    private bool TryRenderWorldOrCachedFrame(ClassicFramebuffer framebuffer, LevelPlayBuffers bufs)
    {
        ref var cf = ref runtime.Core.CursorFrame;

        if (!cf.HasRenderedWorldFrame)
        {
            RenderInitialWorldPreview(framebuffer, bufs);
            return false;
        }

        var fade = bufs.Fade;

        if (cf.HasShakenViewportCursorFrame
            && !(fade.IsFadingIn || fade.IsBlackHold || fade.IsFadingOut || fade.IsFullHold)
            && !cf.SuppressCursorUntilNextTick
            && !cf.LastTickSuppressViewportCursor
            && render.Input.CursorPosition == cf.LastShakenCursorPos
            && render.Input.ActiveCursorRegion == cf.LastShakenCursorRegion)
        {
            bufs.WorldHudShakenCursorPixels.AsSpan().CopyTo(framebuffer.Pixels);
            menuHost.Presenter.Present(framebuffer, fade);
            return true;
        }

        bufs.WorldHudNoCursorPixels.AsSpan().CopyTo(framebuffer.Pixels);
        return false;
    }

    private void RenderInitialWorldPreview(ClassicFramebuffer framebuffer, LevelPlayBuffers bufs)
    {
        RenderPreviewWorldPreservingState(framebuffer, bufs);
        render.HudRenderer.RenderHud(
            bufs.DrawPage,
            render.Input.CursorPosition,
            !bufs.Fade.IsFadingOut,
            render.Input.ActiveCursorRegion,
            HudRenderOptions.OverlaysOnly);
        LevelPlayWorldLookup.ClearRow146(bufs.DrawPage);
        framebuffer.Pixels[..(LevelClassic3DRenderer.ViewportHeight * ClassicFramebuffer.Width)].Clear();
        var viewShake = render.SkyRenderer.IsHurtShakeActive
            ? render.SkyRenderer.ActiveShakeOffset
            : sim.Motor.Bob.WaterBobOffset;
        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, viewShake);
        render.ModernRenderer?.CommitPresentedSnapshot();
        render.HudRenderer.DrawHudPanelAndBars(framebuffer);
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.LoadFlags.HasPreviewOnlyFrame = true;
    }

    private void RenderPreviewWorldPreservingState(ClassicFramebuffer framebuffer, LevelPlayBuffers bufs)
    {
        var renderCarry = session.State.Carryover.Render;
        var savedChasmFrame = renderCarry.ChasmAnimFrame;
        var savedHurtTable = renderCarry.HurtTableKind;
        var savedHurtStep = renderCarry.HurtFlashStep;
        var savedHurtBob = renderCarry.HurtViewBobOffset;
        var savedFloorAnimState = render.Renderer3D.FloorAnimState;
        var savedRngSeed = session.Rng.Seed;
        var savedFogScrollX = render.LightEngine.FogScrollX;
        var savedFogScrollY = render.LightEngine.FogScrollY;
        var savedFogPreview = render.LightEngine.CaptureFogPreviewState();
        var savedDeferFog = render.Renderer3D.DeferFogOverlayToPostPhysics;
        var savedActivateFlat = render.Renderer3D.OnActivateFlatCreature;

        render.SkyRenderer.SuppressDynamicWeatherStep = true;
        render.Renderer3D.DosFrameCounter = Math.Max(0, sim.Ai.FrameCounter - 1);
        render.Renderer3D.DeferFogOverlayToPostPhysics = false;
        render.Renderer3D.OnActivateFlatCreature = null;
        bufs.DrawPage.SetPaletteRgb6(framebuffer.PaletteRgb6);
        bufs.DrawPage.Clear(0);
        render.ModernRenderer?.CapturePreDrawEntSnapshots();
        render.Renderer3D.RenderWorld(bufs.DrawPage);
        render.ModernRenderer?.CapturePreTickSnapshot();
        framebuffer.SetPaletteRgb6(bufs.DrawPage.PaletteRgb6);

        render.LightEngine.RestoreFogPreviewState(in savedFogPreview);
        render.Renderer3D.OnActivateFlatCreature = savedActivateFlat;
        render.Renderer3D.DeferFogOverlayToPostPhysics = savedDeferFog;
        render.SkyRenderer.SuppressDynamicWeatherStep = false;
        render.LightEngine.FogScrollX = savedFogScrollX;
        render.LightEngine.FogScrollY = savedFogScrollY;
        session.Rng.Seed = savedRngSeed;
        renderCarry.ChasmAnimFrame = savedChasmFrame;
        renderCarry.HurtTableKind = savedHurtTable;
        renderCarry.HurtFlashStep = savedHurtStep;
        renderCarry.HurtViewBobOffset = savedHurtBob;
        render.Renderer3D.FloorAnimState = savedFloorAnimState;
    }

    private void DrawGameplayCursorIfVisible(ClassicFramebuffer framebuffer, ClassicPaletteFade fade)
    {
        ref readonly var cf = ref runtime.Core.CursorFrame;
        ref readonly var cs = ref runtime.Core.CursorSave;

        if ((fade.IsFadingIn || fade.IsBlackHold) || cf.SuppressCursorUntilNextTick)
            return;

        if (!cf.LastTickSuppressViewportCursor && !cs.LastTickStatusBarsOverBarCursor)
        {
            if (render.Input.CursorPosition.Y < LevelClassicHudRenderer.HudTopY || !cs.LastTickHudErasedBarCursor)
            {
                var region = fade.IsFadingOut || fade.IsFullHold
                    ? cs.SavedFadeCursorRegion
                    : render.Input.ActiveCursorRegion;
                render.HudRenderer.DrawCursorOverlay(framebuffer, render.Input.CursorPosition, region);
            }

            return;
        }

        if (cf.BarCursorShown)
        {
            render.HudRenderer.DrawCursorOverlay(framebuffer, cf.BarCursorPos, -1);

            if (cs.LastTickStatusBarsOverBarCursor)
                render.HudRenderer.CopyStatusBarsFrom(framebuffer, runtime.Buffers.WorldHudNoCursorPixels);
        }
    }
}
