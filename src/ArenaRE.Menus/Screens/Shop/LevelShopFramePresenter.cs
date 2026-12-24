namespace ArenaRE;

/// <summary>Presents active shop frames, pixel dissolves, transition holds, and Modern Vulkan subscreen overlays.</summary>
[Level]
public class LevelShopFramePresenter(
    AppMenuHost menuHost,
    LevelClassic3DRenderer renderer3D,
    LevelShopServiceRenderer renderer,
    LevelShopRenderModelBuilder modelBuilder,
    LevelShopRuntime runtime,
    LevelModernRenderer? modernRenderer)
{
    /// <summary>Renders the active shop frame, dissolve frame, or palette transition snapshot.</summary>
    public void RenderFrame(bool showPostDissolveCleanBackdrop)
    {
        var overlay = runtime.Data.Nav.ActiveOverlay;
        var isFullScreen2D = overlay is ShopOverlayKind.Spellmaker or ShopOverlayKind.SpellPreview;
        var useModern = !isFullScreen2D && menuHost.RenderSettings.IsModern && modernRenderer is { CanRender: true };

        if (menuHost.Overlay.IsModernUiOwningScreen && menuHost.RenderSettings.IsModern && modernRenderer is { CanRender: true })
        {
            RenderModernUiOwnedFrame(isFullScreen2D);
            return;
        }

        if (TryRenderSpecialFrame(showPostDissolveCleanBackdrop, useModern))
            return;

        RenderLiveShopFrame(isFullScreen2D, useModern);
    }

    /// <summary>Copies the captured 3D interior backdrop (or renders the 3D fallback) into the framebuffer.</summary>
    public void CopyBackdropToFramebuffer()
    {
        if (runtime.Flags.HasBackdrop)
            runtime.Transitions.BackdropPixels.CopyTo(menuHost.Screen.Pixels);
        else renderer3D.RenderWorld(menuHost.Screen);
    }

    /// <summary>Restores the world gameplay VGA palette onto the classic framebuffer.</summary>
    public void RestoreWorldPalette()
    {
        if (menuHost.Assets.WorldPalette != null)
            menuHost.Screen.SetPalette(menuHost.Assets.WorldPalette);
    }

    private void RenderModernUiOwnedFrame(bool isFullScreen2D)
    {
        RestoreWorldPalette();
        modernRenderer!.RenderModernUiScene(
            menuHost.Screen.PaletteRgba8,
            renderer3D.DetailRings,
            0f,
            blankViewport: false,
            drawLiveOverlays: true,
            drawWeapon: !isFullScreen2D && modernRenderer.IsWeaponDrawn);
    }

    private bool TryRenderSpecialFrame(bool showPostDissolveCleanBackdrop, bool useModern)
    {
        var framebuffer = menuHost.Screen;
        var tr = runtime.Transitions;
        ref readonly var flags = ref runtime.Flags;

        if (menuHost.Dissolve.IsActive)
        {
            menuHost.Dissolve.ApplyTo(framebuffer);

            if (useModern)
                PresentModernSubscreen(LevelShopBackdropRenderer.MenuScreenTopY, runtime.Data.Nav.CursorPos, false, true, true);
            else menuHost.Presenter.Present(framebuffer, tr.Fade);

            return true;
        }

        if (showPostDissolveCleanBackdrop)
        {
            RenderPostDissolveCleanBackdrop(useModern);
            return true;
        }

        if (flags.UseTransitionPixels)
        {
            framebuffer.SetPaletteRgb6(tr.TransitionPalRgb6);
            tr.TransitionPixels.CopyTo(framebuffer.Pixels);

            if (useModern)
                PresentModernSubscreen(LevelShopBackdropRenderer.MenuScreenTopY, runtime.Data.Nav.CursorPos, false, true, false);
            else menuHost.Presenter.Present(framebuffer, tr.Fade);

            return true;
        }

        if (flags.ShowRawBackdropDuringHold && flags.HasBackdrop)
        {
            RestoreWorldPalette();
            (flags.HasEntryHoldPixels ? tr.EntryHoldPixels : tr.BackdropPixels).CopyTo(framebuffer.Pixels);

            if (useModern)
                PresentModernSubscreen(LevelClassicHudRenderer.HudTopY, runtime.Data.Nav.CursorPos, false, false, false);
            else menuHost.Presenter.Present(framebuffer, tr.Fade);

            return true;
        }

        return false;
    }

    private void RenderPostDissolveCleanBackdrop(bool useModern)
    {
        var framebuffer = menuHost.Screen;
        RestoreWorldPalette();
        CopyBackdropToFramebuffer();
        var cleanModel = modelBuilder.BuildRenderModel();
        renderer.RenderCleanBackdrop(in cleanModel, runtime.Flags.LingeringHaggleButtonsImg);

        var drawCursor = !cleanModel.Chrome.HideCursor
            && runtime.Data.Nav.ActiveMenuPage != ShopMenuPage.TavernRumorType;

        if (useModern)
        {
            PresentModernSubscreen(
                LevelShopBackdropRenderer.MenuScreenTopY,
                menuHost.CursorPosition,
                drawCursor,
                true,
                false);
            return;
        }

        if (drawCursor)
            menuHost.Ui.DrawCursor(framebuffer, menuHost.CursorPosition);

        menuHost.Presenter.Present(framebuffer, runtime.Transitions.Fade);
    }

    private void RenderLiveShopFrame(bool isFullScreen2D, bool useModern)
    {
        if (!isFullScreen2D)
        {
            RestoreWorldPalette();
            CopyBackdropToFramebuffer();
        }

        var model = modelBuilder.BuildRenderModel();

        if (useModern)
        {
            var drawCursor = !model.Chrome.HideCursor;
            var cursorFreeModel = drawCursor ? model with { Chrome = model.Chrome with { HideCursor = true } } : model;
            renderer.Render(in cursorFreeModel);
            var cursorPos = drawCursor ? renderer.ResolveCursorDrawPos(in model) : model.CursorPos;
            PresentModernSubscreen(LevelShopBackdropRenderer.MenuScreenTopY, cursorPos, drawCursor, true, false);
            return;
        }

        renderer.Render(in model);
        menuHost.Presenter.Present(menuHost.Screen, runtime.Transitions.Fade);
    }

    private void PresentModernSubscreen(
        int bottomPanelTopY, Vec2i cursorPos, bool drawCursor, bool hasForegroundDiff, bool isDissolving)
    {
        var tr = runtime.Transitions;
        var palette = tr.Fade.ResolvePaletteRgba8(menuHost.Screen);
        var input = new ModernSubscreenOverlayInput(
            menuHost.Screen,
            cursorPos,
            bottomPanelTopY,
            drawCursor,
            hasForegroundDiff,
            isDissolving,
            tr.Fade.IsBlackHold,
            isDissolving && menuHost.Dissolve.IsSourceViewportBlanked);
        modernRenderer!.RenderSubscreenFrame(
            in input,
            tr.BackdropPixels,
            tr.DissolveFromPixels,
            tr.DissolveToPixels,
            menuHost.Dissolve.RevealMask,
            palette,
            renderer3D.DetailRings);
    }
}
