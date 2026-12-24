namespace ArenaRE;

/// <summary>Manages classic shop entry holds, dissolves, vision fade-outs, and level exit handoffs.</summary>
[Level]
public class LevelShopTransitions(
    AppMenuHost menuHost,
    AppScreenHandoffState handoff,
    AppWorldLifecycle lifecycle,
    LevelShopServiceRenderer renderer,
    LevelShopRenderModelBuilder modelBuilder,
    LevelShopRuntime runtime,
    LevelShopFramePresenter presenter)
{
    private bool showPostDissolveCleanBackdrop;

    /// <summary>Gets whether Modern UI is active on the menu host.</summary>
    public bool IsModernUiActive => menuHost.IsModernUiActive;

    /// <summary>Builds the current immutable <see cref="ShopRenderModel"/> snapshot for Modern UI binding.</summary>
    public ShopRenderModel BuildModernRenderModel() => modelBuilder.BuildRenderModel();

    /// <summary>Renders the active shop frame, dissolve frame, or palette transition snapshot.</summary>
    public void RenderFrame() => presenter.RenderFrame(showPostDissolveCleanBackdrop);

    /// <summary>Copies the captured 3D interior backdrop (or renders the 3D fallback) into the framebuffer.</summary>
    public void CopyBackdropToFramebuffer() => presenter.CopyBackdropToFramebuffer();

    /// <summary>Restores the world gameplay VGA palette onto the classic framebuffer.</summary>
    public void RestoreWorldPalette() => presenter.RestoreWorldPalette();

    /// <summary>Captures the frozen 3D interior backdrop and begins the initial 3-retrace palette hold.</summary>
    public void CaptureBackdropAndStartEntryHold() => CaptureBackdropAndStartEntryHold(null);

    /// <summary>Captures the frozen 3D interior backdrop and begins the initial 3-retrace hold with a completion hook.</summary>
    public void CaptureBackdropAndStartEntryHold(Action? onEntryHoldComplete)
    {
        presenter.RestoreWorldPalette();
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

    /// <summary>Dissolves a centered shop marble message box in over the current backdrop or screen.</summary>
    public void DissolveMessageBoxIn(string text, byte color, bool preserveCurrentVramAsSource) =>
        DissolveMessageBoxIn(text, color, preserveCurrentVramAsSource, null, false);

    /// <summary>Dissolves a centered shop marble message box in with an optional dismiss completion callback.</summary>
    public void DissolveMessageBoxIn(string text, byte color, bool preserveCurrentVramAsSource, Action? onDismiss) =>
        DissolveMessageBoxIn(text, color, preserveCurrentVramAsSource, onDismiss, false);

    /// <summary>Dissolves a centered shop marble message box in with optional dismiss callback and <c>FONT_A</c> selection.</summary>
    public void DissolveMessageBoxIn(
        string text, byte color, bool preserveCurrentVramAsSource, Action? onDismiss, bool useFontA)
    {
        if (menuHost.IsModernUiActive)
        {
            AssignMessageBoxState(text, color, onDismiss, useFontA);
            runtime.Transitions.PendingDissolveAction = null;
            menuHost.Dissolve.Cancel();
            return;
        }

        presenter.RestoreWorldPalette();
        var framebuffer = menuHost.Screen;
        var tr = runtime.Transitions;

        if (preserveCurrentVramAsSource)
        {
            presenter.CopyBackdropToFramebuffer();
            var curModel = modelBuilder.BuildRenderModel();
            renderer.Render(in curModel);
            framebuffer.Pixels.CopyTo(tr.DissolveFromPixels);
        }

        AssignMessageBoxState(text, color, onDismiss, useFontA);

        presenter.CopyBackdropToFramebuffer();
        var boxModel = modelBuilder.BuildRenderModel();
        renderer.Render(in boxModel);
        framebuffer.Pixels.CopyTo(tr.DissolveToPixels);

        if (!preserveCurrentVramAsSource)
        {
            presenter.CopyBackdropToFramebuffer();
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

        presenter.RestoreWorldPalette();
        var framebuffer = menuHost.Screen;
        var tr = runtime.Transitions;

        presenter.CopyBackdropToFramebuffer();
        var model = modelBuilder.BuildRenderModel();
        renderer.Render(in model);
        framebuffer.Pixels.CopyTo(tr.DissolveFromPixels);

        presenter.CopyBackdropToFramebuffer();
        renderer.RenderCleanBackdrop(in model, runtime.Flags.LingeringHaggleButtonsImg);
        framebuffer.Pixels.CopyTo(tr.DissolveToPixels);

        tr.PendingDissolveAction = onComplete;
        menuHost.Dissolve.Start(tr.DissolveFromPixels, tr.DissolveToPixels);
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
        presenter.RestoreWorldPalette();
        lifecycle.ResumeCurrentLevel();
    }

    private void AssignMessageBoxState(string text, byte color, Action? onDismiss, bool useFontA)
    {
        ref var box = ref runtime.Submodals.MessageBox;
        box.Text = text;
        box.Color = color;
        box.OnDismiss = onDismiss;
        box.UseFontA = useFontA;
        runtime.Data.Nav.StatusMessage = string.Empty;
        runtime.Data.Nav.ActiveOverlay = ShopOverlayKind.MessageBox;
    }
}
