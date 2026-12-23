namespace ArenaRE;

/// <summary>Handles normal-frame HUD interface redraws and shaken/bar software cursor blits.</summary>
[Level]
public class LevelPlayFrameCursorPresenter(
    WorldSession session,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper)
{
    /// <summary>Redraws the classic HUD panel and status bars after a portrait or low-HP serial change.</summary>
    public void RedrawHudInterface(ClassicFramebuffer framebuffer, ClassicFramebuffer drawPage, bool lowHpRedraw, int viewShake)
    {
        if (lowHpRedraw)
            session.Player.Hud.HudPortraitDirty = true;

        runtime.Core.CursorSave.ActiveClipBottom = ClassicFramebuffer.Height;
        renderHelper.RenderHub.HudRenderer.DrawHudPanelAndBars(framebuffer);
        renderHelper.RenderHub.SkyRenderer.ResetWeatherDrops();

        if (viewShake != 0 && runtime.Core.CursorFrame.HasRenderedWorldFrame && !runtime.Core.LoadFlags.HasPreviewOnlyFrame)
            LevelClassic3DRenderer.PresentViewWithShake(drawPage, framebuffer, 0);
    }

    /// <summary>Updates bar-cursor latches and draws the shaken viewport, normal, or cached HUD-bar cursor overlay.</summary>
    public void DrawNormalFrameCursor(
        ClassicFramebuffer framebuffer,
        LevelPlayBuffers bufs,
        int viewShake,
        bool suppressViewportCursor,
        bool suppressBarCursor,
        bool lowHpInterfaceRedraw,
        bool hudInterfaceRedraw)
    {
        var render = renderHelper.RenderHub;
        var cursorPos = render.Input.CursorPosition;
        ref var cf = ref runtime.Core.CursorFrame;
        UpdateBarCursorState(cursorPos, suppressBarCursor, hudInterfaceRedraw, ref cf);

        if (!suppressViewportCursor && cursorPos.Y < LevelClassicHudRenderer.HudTopY && viewShake != 0)
        {
            render.HudRenderer.DrawCursorOverlay(bufs.DrawPage, cursorPos, render.Input.ActiveCursorRegion);
            LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, viewShake);
            framebuffer.Pixels.CopyTo(bufs.WorldHudShakenCursorPixels);
            cf.HasShakenViewportCursorFrame = true;
            cf.LastShakenCursorPos = cursorPos;
            cf.LastShakenCursorRegion = render.Input.ActiveCursorRegion;
            return;
        }

        var cursorInBar = cursorPos.Y >= LevelClassicHudRenderer.HudTopY;
        var suppressCurrentCursor = cursorInBar ? suppressBarCursor : suppressViewportCursor;

        if (!suppressCurrentCursor && !lowHpInterfaceRedraw && !(hudInterfaceRedraw && cursorInBar))
        {
            render.HudRenderer.DrawCursorOverlay(framebuffer, cursorPos, render.Input.ActiveCursorRegion);
        }
        else if (cf.BarCursorShown)
        {
            render.HudRenderer.DrawCursorOverlay(framebuffer, cf.BarCursorPos, -1);

            if (suppressBarCursor)
            {
                render.HudRenderer.CopyStatusBarsFrom(framebuffer, bufs.WorldHudNoCursorPixels);
                runtime.Core.CursorSave.LastTickStatusBarsOverBarCursor = true;
            }
        }
    }

    private void UpdateBarCursorState(
        Vec2i cursorPos,
        bool suppressBarCursor,
        bool hudInterfaceRedraw,
        ref PlayCursorFrameState cf)
    {
        runtime.Core.CursorSave.LastTickHudErasedBarCursor = hudInterfaceRedraw;
        runtime.Core.CursorSave.LastTickStatusBarsOverBarCursor = false;

        if (hudInterfaceRedraw)
        {
            cf.BarCursorShown = false;
            return;
        }

        if (suppressBarCursor)
            return;

        if (cursorPos.Y >= LevelClassicHudRenderer.HudTopY)
        {
            cf.BarCursorShown = true;
            cf.BarCursorPos = cursorPos;
        }
        else cf.BarCursorShown = false;
    }
}
