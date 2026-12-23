namespace ArenaRE;

/// <summary>Manages classic shop entry holds, dissolves, backdrop rendering, vision fade-outs, and level exit.</summary>
[Level]
public class LevelShopTransitions(
    AppMenuHost menuHost,
    AppScreenHandoffState handoff,
    AppWorldLifecycle lifecycle,
    LevelClassic3DRenderer renderer3D,
    LevelShopServiceRenderer renderer,
    LevelShopRenderModelBuilder modelBuilder,
    LevelShopRuntime runtime,
    LevelModernRenderer? modernRenderer)
{
    private bool showPostDissolveCleanBackdrop;

    /// <summary>Builds the current immutable <see cref="ShopRenderModel"/> snapshot for Modern UI binding.</summary>
    public ShopRenderModel BuildModernRenderModel() => modelBuilder.BuildRenderModel();

    /// <summary>Captures the frozen 3D interior backdrop and begins the initial 3-retrace palette hold.</summary>
    public void CaptureBackdropAndStartEntryHold() => CaptureBackdropAndStartEntryHold(null);

    /// <summary>Captures the frozen 3D interior backdrop and begins the initial 3-retrace hold with a completion hook.</summary>
    public void CaptureBackdropAndStartEntryHold(Action? onEntryHoldComplete)
    {
        RestoreWorldPalette();
        var tr = runtime.Transitions;
        ref var flags = ref runtime.Flags;
        menuHost.Screen.Pixels.CopyTo(tr.BackdropPixels);
        flags.HasBackdrop = true;

        if (handoff.PendingShopEntryHoldPixels is { } holdPx && holdPx.Length == tr.EntryHoldPixels.Length)
        {
            holdPx.AsSpan().CopyTo(tr.EntryHoldPixels);
            flags.HasEntryHoldPixels = true;
            handoff.PendingShopEntryHoldPixels = null;
        }
        else flags.HasEntryHoldPixels = false;

        menuHost.Dissolve.Cancel();

        if (menuHost.IsModernUiActive)
        {
            flags.ShowRawBackdropDuringHold = false;
            tr.Fade.Reset();
            onEntryHoldComplete?.Invoke();
            return;
        }

        flags.ShowRawBackdropDuringHold = true;
        tr.Fade.StartFullHold(ClassicPaletteFade.FastFadeRetraces, () =>
        {
            runtime.Flags.ShowRawBackdropDuringHold = false;
            onEntryHoldComplete?.Invoke();
        });
    }

    /// <summary>Advances active dissolve or palette fade transitions; returns true while input should wait.</summary>
    public bool StepTransitions(double delta)
    {
        var dissolve = menuHost.Dissolve;
        var tr = runtime.Transitions;

        showPostDissolveCleanBackdrop = false;

        if (dissolve.IsActive)
        {
            if (dissolve.Update(delta))
            {
                var next = tr.PendingDissolveAction;
                tr.PendingDissolveAction = null;
                next?.Invoke();

                if (next != null
                    && !menuHost.IsModernUiActive
                    && runtime.Data.Nav.ActiveOverlay == ShopOverlayKind.None
                    && !dissolve.IsActive
                    && !tr.Fade.IsFading)
                {
                    showPostDissolveCleanBackdrop = true;
                }
            }

            return true;
        }

        var wasFading = tr.Fade.IsFading;
        tr.Fade.Update(delta);

        if (tr.Fade.IsFading)
            return true;

        return wasFading
            && runtime.Data.Nav.ActiveOverlay == ShopOverlayKind.Spellmaker
            && runtime.Submodals.SpellmakerEditor.SubOverlay == SpellmakerSubOverlayKind.EffectForm;
    }

    /// <summary>Renders the active shop frame, dissolve frame, or palette transition snapshot.</summary>
    public void RenderFrame()
    {
        var framebuffer = menuHost.Screen;
        var dissolve = menuHost.Dissolve;
        var tr = runtime.Transitions;
        ref readonly var flags = ref runtime.Flags;
        var overlay = runtime.Data.Nav.ActiveOverlay;
        var isFullScreen2D = overlay is ShopOverlayKind.Spellmaker or ShopOverlayKind.SpellPreview;
        var useModern = !isFullScreen2D && menuHost.RenderSettings.IsModern && modernRenderer is { CanRender: true };

        if (menuHost.Overlay.IsModernUiOwningScreen && menuHost.RenderSettings.IsModern && modernRenderer is { CanRender: true })
        {
            RestoreWorldPalette();
            modernRenderer.RenderModernUiScene(
                framebuffer.PaletteRgba8,
                renderer3D.DetailRings,
                0f,
                blankViewport: false,
                drawLiveOverlays: true,
                drawWeapon: !isFullScreen2D && modernRenderer.IsWeaponDrawn);
            return;
        }

        if (dissolve.IsActive)
        {
            dissolve.ApplyTo(framebuffer);

            if (useModern)
                PresentModernSubscreen(LevelShopBackdropRenderer.MenuScreenTopY, runtime.Data.Nav.CursorPos, false, true, true);
            else menuHost.Presenter.Present(framebuffer, tr.Fade);

            return;
        }

        if (showPostDissolveCleanBackdrop)
        {
            RestoreWorldPalette();
            CopyBackdropToFramebuffer();
            var cleanModel = modelBuilder.BuildRenderModel();
            renderer.RenderCleanBackdrop(in cleanModel, runtime.Flags.LingeringHaggleButtonsImg);

            if (useModern)
                PresentModernSubscreen(LevelShopBackdropRenderer.MenuScreenTopY, menuHost.CursorPosition, !cleanModel.Chrome.HideCursor, true, false);
            else
            {
                if (!cleanModel.Chrome.HideCursor)
                    menuHost.Ui.DrawCursor(framebuffer, menuHost.CursorPosition);

                menuHost.Presenter.Present(framebuffer, tr.Fade);
            }

            return;
        }

        if (flags.UseTransitionPixels)
        {
            framebuffer.SetPaletteRgb6(tr.TransitionPalRgb6);
            tr.TransitionPixels.CopyTo(framebuffer.Pixels);

            if (useModern)
                PresentModernSubscreen(LevelShopBackdropRenderer.MenuScreenTopY, runtime.Data.Nav.CursorPos, false, true, false);
            else menuHost.Presenter.Present(framebuffer, tr.Fade);

            return;
        }

        if (flags.ShowRawBackdropDuringHold && flags.HasBackdrop)
        {
            RestoreWorldPalette();
            (flags.HasEntryHoldPixels ? tr.EntryHoldPixels : tr.BackdropPixels).CopyTo(framebuffer.Pixels);

            if (useModern)
                PresentModernSubscreen(LevelClassicHudRenderer.HudTopY, runtime.Data.Nav.CursorPos, false, false, false);
            else menuHost.Presenter.Present(framebuffer, tr.Fade);

            return;
        }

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
        menuHost.Presenter.Present(framebuffer, tr.Fade);
    }

    private void PresentModernSubscreen(int bottomPanelTopY, Vec2i cursorPos, bool drawCursor, bool hasForegroundDiff, bool isDissolving)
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

    /// <summary>Dissolves a centered shop marble message box in over the current backdrop or screen.</summary>
    public void DissolveMessageBoxIn(string text, byte color, bool preserveCurrentVramAsSource) =>
        DissolveMessageBoxIn(text, color, preserveCurrentVramAsSource, null, false);

    /// <summary>Dissolves a centered shop marble message box in with an optional dismiss completion callback.</summary>
    public void DissolveMessageBoxIn(string text, byte color, bool preserveCurrentVramAsSource, Action? onDismiss) =>
        DissolveMessageBoxIn(text, color, preserveCurrentVramAsSource, onDismiss, false);

    /// <summary>Dissolves a centered shop marble message box in with optional dismiss callback and <c>FONT_A</c> selection.</summary>
    public void DissolveMessageBoxIn(string text, byte color, bool preserveCurrentVramAsSource, Action? onDismiss, bool useFontA)
    {
        if (menuHost.IsModernUiActive)
        {
            ref var modernBox = ref runtime.Submodals.MessageBox;
            modernBox.Text = text;
            modernBox.Color = color;
            modernBox.OnDismiss = onDismiss;
            modernBox.UseFontA = useFontA;
            runtime.Data.Nav.StatusMessage = string.Empty;
            runtime.Data.Nav.ActiveOverlay = ShopOverlayKind.MessageBox;
            runtime.Transitions.PendingDissolveAction = null;
            menuHost.Dissolve.Cancel();
            return;
        }

        RestoreWorldPalette();
        var framebuffer = menuHost.Screen;
        var tr = runtime.Transitions;

        if (preserveCurrentVramAsSource)
        {
            CopyBackdropToFramebuffer();
            var curModel = modelBuilder.BuildRenderModel();
            renderer.Render(in curModel);
            framebuffer.Pixels.CopyTo(tr.DissolveFromPixels);
        }

        ref var box = ref runtime.Submodals.MessageBox;
        box.Text = text;
        box.Color = color;
        box.OnDismiss = onDismiss;
        box.UseFontA = useFontA;
        runtime.Data.Nav.StatusMessage = string.Empty;
        runtime.Data.Nav.ActiveOverlay = ShopOverlayKind.MessageBox;

        CopyBackdropToFramebuffer();
        var boxModel = modelBuilder.BuildRenderModel();
        renderer.Render(in boxModel);
        framebuffer.Pixels.CopyTo(tr.DissolveToPixels);

        if (!preserveCurrentVramAsSource)
        {
            CopyBackdropToFramebuffer();
            renderer.RenderCleanBackdrop(in boxModel, runtime.Flags.LingeringHaggleButtonsImg);
            framebuffer.Pixels.CopyTo(tr.DissolveFromPixels);
        }

        tr.PendingDissolveAction = null;
        menuHost.Dissolve.Start(tr.DissolveFromPixels, tr.DissolveToPixels);
    }

    /// <summary>Dissolves an active shop message box or stacked menu out to the clean <c>MENUSCRN.IMG</c> backdrop.</summary>
    public void DissolveCurrentOverlayOut(Action onComplete)
    {
        if (menuHost.IsModernUiActive)
        {
            menuHost.Dissolve.Cancel();
            runtime.Transitions.PendingDissolveAction = null;
            onComplete();
            return;
        }

        RestoreWorldPalette();
        var framebuffer = menuHost.Screen;
        var tr = runtime.Transitions;

        CopyBackdropToFramebuffer();
        var model = modelBuilder.BuildRenderModel();
        renderer.Render(in model);
        framebuffer.Pixels.CopyTo(tr.DissolveFromPixels);

        CopyBackdropToFramebuffer();
        renderer.RenderCleanBackdrop(in model, runtime.Flags.LingeringHaggleButtonsImg);
        framebuffer.Pixels.CopyTo(tr.DissolveToPixels);

        tr.PendingDissolveAction = onComplete;
        menuHost.Dissolve.Start(tr.DissolveFromPixels, tr.DissolveToPixels);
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

    /// <summary>Fades out to black and launches a dream or Imperial Palace audience vision sequence.</summary>
    public void FadeOutToVision(VisionRequest request)
    {
        if (menuHost.IsModernUiActive)
        {
            runtime.Transitions.Fade.Reset();
            lifecycle.OpenVision(request);
            return;
        }

        runtime.Transitions.Fade.StartFadeOut(() => lifecycle.OpenVision(request));
    }

    /// <summary>Returns from the building service screen to active 3D level gameplay.</summary>
    public void ExitShopToLevel()
    {
        if (!menuHost.IsModernUiActive)
        {
            if (runtime.Flags.VisitedSpellmaker)
                handoff.PendingResumeTopOverlayPixels = runtime.Transitions.TransitionPixels;

            var (boundedPos, rawPos) = runtime.ConsumeMenuExitCursor(menuHost.CursorPosition);
            handoff.PendingTravelCursorHandoff = new(boundedPos, null, boundedPos.Y, rawPos);
        }
        else runtime.ClearMenuExitCursor();

        handoff.RedrawHudOnSkipFadeInResume = true;

        RestoreWorldPalette();
        lifecycle.ResumeCurrentLevel();
    }
}
