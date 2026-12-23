namespace ArenaRE;

/// <summary>Manages palette uploads, fades, and message-box dissolves for <c>BUYSPELL.IMG</c> and <c>SPELLMKR.IMG</c>.</summary>
[Level]
public class LevelShopSpellmakerTransitions(
    AppMenuHost menuHost,
    LevelShopServiceRenderer renderer,
    LevelShopRenderModelBuilder modelBuilder,
    LevelShopRuntime runtime,
    LevelShopTransitions transitions)
{
    /// <summary>Restores the world gameplay VGA palette onto the classic framebuffer.</summary>
    public void RestoreWorldPalette() => transitions.RestoreWorldPalette();

    /// <summary>Uploads the <c>BUYSPELL.IMG</c> palette over the clean Guild backdrop before entering spell preview.</summary>
    public void StartSpellPreviewEnter(Action onComplete)
    {
        if (menuHost.IsModernUiActive)
        {
            onComplete();
            return;
        }

        var assets = menuHost.Assets;
        var buyPal = (assets.TryGetImage("BUYSPELL.IMG") ?? assets.TryGetImage("SPELLMKR.IMG"))?.Palette;

        if (buyPal == null || assets.WorldPalette == null)
        {
            onComplete();
            return;
        }

        transitions.CopyBackdropToFramebuffer();
        var baseModel = modelBuilder.BuildRenderModel();
        var cleanModel = baseModel with { Chrome = baseModel.Chrome with { ShowGoldLeft = false } };
        renderer.RenderCleanBackdrop(in cleanModel, runtime.Flags.LingeringHaggleButtonsImg);

        var tr = runtime.Transitions;
        menuHost.Screen.Pixels.CopyTo(tr.TransitionPixels);
        assets.WorldPalette.Rgb6.CopyTo(tr.TransitionPalRgb6);
        runtime.Flags.UseTransitionPixels = true;
        tr.Fade.StartDirectUpload(
            assets.WorldPalette.Rgb6,
            buyPal.Rgb6,
            () =>
            {
                runtime.Flags.UseTransitionPixels = false;
                onComplete();
            });
    }

    /// <summary>Restores the world palette via direct upload before exiting <c>BUYSPELL.IMG</c> back to the spell list.</summary>
    public void StartSpellPreviewExit(Action onComplete)
    {
        if (menuHost.IsModernUiActive)
        {
            transitions.RestoreWorldPalette();
            onComplete();
            return;
        }

        var assets = menuHost.Assets;
        var buyPal = (assets.TryGetImage("BUYSPELL.IMG") ?? assets.TryGetImage("SPELLMKR.IMG"))?.Palette;

        if (buyPal == null || assets.WorldPalette == null)
        {
            transitions.RestoreWorldPalette();
            onComplete();
            return;
        }

        var curModel = modelBuilder.BuildRenderModel();
        renderer.Render(in curModel);
        var tr = runtime.Transitions;
        menuHost.Screen.Pixels.CopyTo(tr.TransitionPixels);
        buyPal.Rgb6.CopyTo(tr.TransitionPalRgb6);
        runtime.Flags.UseTransitionPixels = true;
        tr.Fade.StartDirectUpload(
            buyPal.Rgb6,
            assets.WorldPalette.Rgb6,
            () =>
            {
                runtime.Flags.UseTransitionPixels = false;
                transitions.RestoreWorldPalette();
                onComplete();
            });
    }

    /// <summary>Runs the 3-retrace palette hold and <c>SPELLMKR.IMG</c> palette upload before entering Spellmaker.</summary>
    public void StartSpellmakerEnter(Action onComplete)
    {
        if (menuHost.IsModernUiActive)
        {
            onComplete();
            return;
        }

        var assets = menuHost.Assets;
        var smPal = assets.TryGetImage("SPELLMKR.IMG")?.Palette;

        if (smPal == null || assets.WorldPalette == null)
        {
            onComplete();
            return;
        }

        transitions.CopyBackdropToFramebuffer();
        var cleanModel = modelBuilder.BuildRenderModel();
        renderer.RenderCleanBackdrop(in cleanModel, runtime.Flags.LingeringHaggleButtonsImg);

        var tr = runtime.Transitions;
        menuHost.Screen.Pixels.CopyTo(tr.TransitionPixels);
        assets.WorldPalette.Rgb6.CopyTo(tr.TransitionPalRgb6);
        runtime.Flags.UseTransitionPixels = true;
        tr.Fade.StartFullHold(
            ClassicPaletteFade.FastFadeRetraces,
            () => tr.Fade.StartDirectUpload(
                assets.WorldPalette.Rgb6,
                smPal.Rgb6,
                () =>
                {
                    runtime.Flags.UseTransitionPixels = false;
                    onComplete();
                }));
    }

    /// <summary>Fades Spellmaker out to black, resets editor state, and fades the clean Guild backdrop back in.</summary>
    public void StartSpellmakerExit(Action onResetState)
    {
        if (menuHost.IsModernUiActive)
        {
            transitions.RestoreWorldPalette();
            onResetState();
            return;
        }

        var assets = menuHost.Assets;
        var smPal = assets.TryGetImage("SPELLMKR.IMG")?.Palette;

        if (smPal == null || assets.WorldPalette == null)
        {
            transitions.RestoreWorldPalette();
            onResetState();
            return;
        }

        var curModel = modelBuilder.BuildRenderModel();
        renderer.Render(in curModel);
        var tr = runtime.Transitions;
        menuHost.Screen.Pixels.CopyTo(tr.TransitionPixels);
        smPal.Rgb6.CopyTo(tr.TransitionPalRgb6);
        runtime.Flags.UseTransitionPixels = true;

        tr.Fade.StartFadeOut(
            () => CompleteSpellmakerExitBlackHold(assets.WorldPalette, onResetState),
            ClassicPaletteFade.DefaultFadeOutSteps,
            ClassicPaletteFade.FastFadeRetraces);
    }

    /// <summary>Holds the active <c>SPELLMKR.IMG</c> frame for a 3-retrace palette refresh before running the callback.</summary>
    public void HoldSpellmakerPaletteRefresh(Action? onComplete, bool hideCursor) =>
        HoldSpellmakerRetraces(ClassicPaletteFade.FastFadeRetraces, onComplete, hideCursor);

    /// <summary>Holds the active Spellmaker effect form for 8 vertical retraces before applying the deferred update.</summary>
    public void HoldEffectFormDebounce(Action? onComplete) =>
        HoldSpellmakerRetraces(8, onComplete, false);

    /// <summary>Holds the current screen frame for 8 vertical retraces before presenting a newly opened effect form.</summary>
    public void HoldEffectFormOpen(Action onComplete)
    {
        if (menuHost.IsModernUiActive)
        {
            onComplete();
            return;
        }

        var smPal = menuHost.Assets.TryGetImage("SPELLMKR.IMG")?.Palette;

        if (smPal == null)
        {
            onComplete();
            return;
        }

        var curModel = modelBuilder.BuildRenderModel();
        renderer.Render(in curModel);

        var tr = runtime.Transitions;
        menuHost.Screen.Pixels.CopyTo(tr.TransitionPixels);
        smPal.Rgb6.CopyTo(tr.TransitionPalRgb6);
        runtime.Flags.UseTransitionPixels = true;
        tr.Fade.StartFullHold(
            8,
            () =>
            {
                runtime.Flags.UseTransitionPixels = false;
                onComplete();
            });
    }

    private void HoldSpellmakerRetraces(int retraces, Action? onComplete, bool hideCursor)
    {
        if (menuHost.IsModernUiActive)
        {
            onComplete?.Invoke();
            return;
        }

        var smPal = menuHost.Assets.TryGetImage("SPELLMKR.IMG")?.Palette;

        if (smPal == null)
        {
            onComplete?.Invoke();
            return;
        }

        var baseModel = modelBuilder.BuildRenderModel();
        var curModel = hideCursor ? baseModel with { Chrome = baseModel.Chrome with { HideCursor = true } } : baseModel;
        renderer.Render(in curModel);

        var tr = runtime.Transitions;
        menuHost.Screen.Pixels.CopyTo(tr.TransitionPixels);
        smPal.Rgb6.CopyTo(tr.TransitionPalRgb6);
        runtime.Flags.UseTransitionPixels = true;
        tr.Fade.StartFullHold(
            retraces,
            () =>
            {
                runtime.Flags.UseTransitionPixels = false;
                onComplete?.Invoke();
            });
    }

    /// <summary>Dissolves a Spellmaker marble message box in over <c>SPELLMKR.IMG</c>.</summary>
    public void StartSpellmakerMessageDissolveIn(bool pendingCommit, string message)
    {
        var tr = runtime.Transitions;

        if (menuHost.IsModernUiActive)
        {
            var modernLists = runtime.Submodals.SpellmakerLists;
            modernLists.PendingBuyCommit = pendingCommit;
            modernLists.MessageBoxText = message;
            runtime.Submodals.SpellmakerEditor.SubOverlay = SpellmakerSubOverlayKind.MessageBox;
            tr.PendingDissolveAction = null;
            menuHost.Dissolve.Cancel();
            return;
        }

        var curModel = modelBuilder.BuildRenderModel();
        renderer.Render(in curModel);
        menuHost.Screen.Pixels.CopyTo(tr.DissolveFromPixels);

        var lists = runtime.Submodals.SpellmakerLists;
        lists.PendingBuyCommit = pendingCommit;
        lists.MessageBoxText = message;
        runtime.Submodals.SpellmakerEditor.SubOverlay = SpellmakerSubOverlayKind.MessageBox;

        var boxModel = modelBuilder.BuildRenderModel();
        renderer.Render(in boxModel);
        menuHost.Screen.Pixels.CopyTo(tr.DissolveToPixels);
        tr.PendingDissolveAction = null;
        menuHost.Dissolve.Start(tr.DissolveFromPixels, tr.DissolveToPixels);
    }

    /// <summary>Dissolves the Spellmaker marble message box back out to the clean <c>SPELLMKR.IMG</c> canvas.</summary>
    public void StartSpellmakerMessageDissolveOut(Action onComplete)
    {
        if (menuHost.IsModernUiActive)
        {
            menuHost.Dissolve.Cancel();
            runtime.Transitions.PendingDissolveAction = null;
            onComplete();
            return;
        }

        var tr = runtime.Transitions;
        var boxModel = modelBuilder.BuildRenderModel();
        renderer.Render(in boxModel);
        menuHost.Screen.Pixels.CopyTo(tr.DissolveFromPixels);

        ref var sm = ref runtime.Submodals.SpellmakerEditor;
        var prevSub = sm.SubOverlay;
        sm.SubOverlay = SpellmakerSubOverlayKind.None;
        var baseClean = modelBuilder.BuildRenderModel();
        var cleanSmModel = baseClean with { Chrome = baseClean.Chrome with { HideCursor = true } };
        renderer.Render(in cleanSmModel);
        menuHost.Screen.Pixels.CopyTo(tr.DissolveToPixels);
        sm.SubOverlay = prevSub;

        tr.PendingDissolveAction = onComplete;
        menuHost.Dissolve.Start(tr.DissolveFromPixels, tr.DissolveToPixels);
    }

    /// <summary>Dissolves the Spellmaker Effects action submenu back out to the <c>SPELLMKR.IMG</c> canvas.</summary>
    public void StartSpellmakerActionMenuDissolveOut(Action onComplete)
    {
        if (menuHost.IsModernUiActive)
        {
            menuHost.Dissolve.Cancel();
            runtime.Transitions.PendingDissolveAction = null;
            onComplete();
            return;
        }

        var tr = runtime.Transitions;
        var menuModel = modelBuilder.BuildRenderModel();
        renderer.Render(in menuModel);
        menuHost.Screen.Pixels.CopyTo(tr.DissolveFromPixels);

        ref var sm = ref runtime.Submodals.SpellmakerEditor;
        var prevSub = sm.SubOverlay;
        sm.SubOverlay = SpellmakerSubOverlayKind.None;
        var baseClean = modelBuilder.BuildRenderModel();
        var cleanSmModel = baseClean with { Chrome = baseClean.Chrome with { HideCursor = true } };
        renderer.Render(in cleanSmModel);
        menuHost.Screen.Pixels.CopyTo(tr.DissolveToPixels);
        sm.SubOverlay = prevSub;

        tr.PendingDissolveAction = onComplete;
        menuHost.Dissolve.Start(tr.DissolveFromPixels, tr.DissolveToPixels);
    }

    private void CompleteSpellmakerExitBlackHold(ArenaPalette worldPalette, Action onResetState)
    {
        var tr = runtime.Transitions;
        tr.TransitionPixels.AsSpan().Clear();
        tr.Fade.StartBlackHold(
            ClassicPaletteFade.FastFadeRetraces,
            () =>
            {
                transitions.RestoreWorldPalette();
                onResetState();
                transitions.CopyBackdropToFramebuffer();
                var cleanModel = modelBuilder.BuildRenderModel();
                renderer.RenderCleanBackdrop(in cleanModel, runtime.Flags.LingeringHaggleButtonsImg);
                menuHost.Screen.Pixels.CopyTo(tr.TransitionPixels);
                worldPalette.Rgb6.CopyTo(tr.TransitionPalRgb6);
                tr.Fade.StartFadeIn(
                    ClassicPaletteFade.DefaultFadeInSteps,
                    ClassicPaletteFade.FastFadeRetraces,
                    () => runtime.Flags.UseTransitionPixels = false);
            });
    }
}
