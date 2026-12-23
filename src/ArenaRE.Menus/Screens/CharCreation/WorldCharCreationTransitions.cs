namespace ArenaRE;

/// <summary>Drives fades, pixel dissolves, palette-upload waits, and scroll preambles for character creation.</summary>
[World]
public class WorldCharCreationTransitions(
    AppMenuHost host,
    AppCharCreationRenderer renderer,
    WorldCharCreationRuntime runtime,
    WorldCharCreationFramePresenter presenter)
{
    private readonly byte[] dissolveFrom = new byte[ClassicFramebuffer.PixelCount];
    private readonly byte[] dissolveTo = new byte[ClassicFramebuffer.PixelCount];

    /// <summary>Gets whether any dissolve, fade, scroll-unroll, or retrace wait is actively running.</summary>
    public bool IsTransitioning =>
        host.Dissolve.IsActive
        || runtime.Transitions.PendingAfterDissolve != null
        || runtime.Fade.IsFading
        || runtime.ScrollAnim.IsPlayingGenericScroll
        || (!host.IsModernUiActive
            && runtime.Flow.Overlay == CharCreationOverlayKind.QuizAnswerMovie
            && runtime.Quiz.Movie.MovieFinished)
        || runtime.Flow.Overlay == CharCreationOverlayKind.ProvinceUnroll
        || runtime.Sheet.PendingAttrClickTimer > 0.0
        || runtime.Transitions.SecondPaletteWaitTimer > 0.0;

    /// <summary>Cancels any active dissolve.</summary>
    public void CancelDissolve() => host.Dissolve.Cancel();

    /// <summary>Renders and presents the current character creation frame.</summary>
    public void RenderFrame() => presenter.RenderFrame();

    /// <summary>Resolves the effective 320x200 classic cursor coordinate, honoring stacked-menu warps and bounds.</summary>
    public Vec2i ResolveCursorPos() => presenter.ResolveCursorPos();

    /// <summary>Clears any active stacked-menu cursor warp override after an explicit pointer move.</summary>
    public void ClearPendingCursorOverride() => presenter.ClearPendingCursorOverride();

    /// <summary>Draws the clean Modern UI stage backdrop, province map, or paperdoll pixels without presenting.</summary>
    public void ModernDrawBackdropPixels() => presenter.DrawModernBackdropToFramebuffer();

    /// <summary>Advances pre-input retrace waits, delayed arrow-click timers, and palette fades; returns true if busy.</summary>
    public bool StepTimersAndFade(double delta)
    {
        if (StepSecondPaletteWait(delta))
            return true;

        if (StepPendingAttrClick(delta))
            return true;

        var wasFading = runtime.Fade.IsFading || runtime.Fade.IsFadingOut;
        runtime.Fade.Update(delta);
        return wasFading || runtime.Fade.IsFading || runtime.Fade.IsFadingOut;
    }

    /// <summary>Advances active pixel dissolves and optional generic scroll preambles; returns true if busy.</summary>
    public bool StepDissolveAndScroll(double delta, bool clicked)
    {
        if (host.Dissolve.IsActive)
        {
            StepDissolve(delta, clicked);
            return true;
        }

        if (runtime.ScrollAnim.IsPlayingGenericScroll)
        {
            UpdateGenericScrollPreamble(delta, clicked);
            return true;
        }

        return false;
    }

    /// <summary>Transitions between stages using a palette fade across palette groups or a pixel dissolve within the same group.</summary>
    public void TransitionStage(Action applyMutation, CharCreationStage targetStage, bool skipFadeIn)
    {
        if (host.IsModernUiActive)
        {
            applyMutation();
            host.Dissolve.Cancel();
            runtime.Fade.Reset();
            return;
        }

        if (GetPaletteGroup(runtime.Flow.Stage) != GetPaletteGroup(targetStage))
        {
            runtime.Fade.StartFadeOut(() =>
            {
                applyMutation();
                host.Dissolve.Cancel();

                if (skipFadeIn)
                    runtime.Fade.Reset();
                else runtime.Fade.StartFadeIn();
            });
            return;
        }

        TransitionWithDissolve(applyMutation);
    }

    /// <summary>Cross-dissolves the entire 320x200 screen across <paramref name="applyMutation"/>.</summary>
    public void TransitionWithDissolve(Action applyMutation) =>
        TransitionWithDissolve(applyMutation, new(new(0, 0), new(ClassicFramebuffer.Width, ClassicFramebuffer.Height)));

    /// <summary>Cross-dissolves a sub-rectangle across <paramref name="applyMutation"/>.</summary>
    public void TransitionWithDissolve(Action applyMutation, Box2i region) =>
        TransitionWithDissolve(applyMutation, region, null);

    /// <summary>Cross-dissolves a sub-rectangle across <paramref name="applyMutation"/>, then runs <paramref name="afterDissolve"/>.</summary>
    public void TransitionWithDissolve(Action applyMutation, Box2i region, Action? afterDissolve)
    {
        if (host.IsModernUiActive)
        {
            applyMutation();
            host.Dissolve.Cancel();
            runtime.Transitions.PendingAfterDissolve = null;
            afterDissolve?.Invoke();
            return;
        }

        presenter.RenderCurrentStage(false, false, false);
        host.Screen.Pixels.CopyTo(dissolveFrom);
        applyMutation();
        presenter.RenderCurrentStage(false, false, false);
        host.Screen.Pixels.CopyTo(dissolveTo);
        runtime.Transitions.PendingAfterDissolve = afterDissolve;
        host.Dissolve.Start(
            dissolveFrom,
            dissolveTo,
            region.Min.X,
            region.Min.Y,
            region.Max.X - region.Min.X,
            region.Max.Y - region.Min.Y);
    }

    /// <summary>Dissolves the active dialog out to its clean stage backdrop, then invokes <paramref name="afterDissolve"/>.</summary>
    public void DissolveOutToBackdrop(Action afterDissolve, bool keepCursor)
    {
        if (host.IsModernUiActive)
        {
            host.Dissolve.Cancel();
            runtime.Transitions.PendingAfterDissolve = null;
            afterDissolve();
            return;
        }

        bool? caretOverride = runtime.Flow.Stage == CharCreationStage.EnterName ? null : false;
        presenter.RenderCurrentStage(keepCursor, false, caretOverride);
        host.Screen.Pixels.CopyTo(dissolveFrom);
        presenter.RenderCurrentStage(false, true, false);
        host.Screen.Pixels.CopyTo(dissolveTo);
        runtime.Transitions.PendingAfterDissolve = afterDissolve;
        host.Dissolve.Start(dissolveFrom, dissolveTo);
    }

    /// <summary>Applies <paramref name="applyNewOverlay"/> and dissolves it in from the clean stage backdrop.</summary>
    public void DissolveInFromBackdrop(Action applyNewOverlay) =>
        DissolveInFromBackdrop(applyNewOverlay, new(new(0, 0), new(ClassicFramebuffer.Width, ClassicFramebuffer.Height)));

    /// <summary>Applies <paramref name="applyNewOverlay"/> and dissolves <paramref name="region"/> in from the clean stage backdrop.</summary>
    public void DissolveInFromBackdrop(Action applyNewOverlay, Box2i region)
    {
        if (host.IsModernUiActive)
        {
            applyNewOverlay();
            host.Dissolve.Cancel();
            return;
        }

        applyNewOverlay();
        presenter.RenderCurrentStage(false, true, false);
        host.Screen.Pixels.CopyTo(dissolveFrom);
        presenter.RenderCurrentStage(false, false, false);
        host.Screen.Pixels.CopyTo(dissolveTo);
        host.Dissolve.Start(
            dissolveFrom,
            dissolveTo,
            region.Min.X,
            region.Min.Y,
            region.Max.X - region.Min.X,
            region.Max.Y - region.Min.Y);
    }

    /// <summary>Runs the multi-step gender-menu dissolve, fade out, Tamriel palette upload, and province intro dissolve-in.</summary>
    public void BeginProvinceTransition(bool isFemale)
    {
        if (host.IsModernUiActive)
        {
            host.Dissolve.Cancel();
            runtime.Fade.Reset();
            runtime.Draft.Identity.IsFemale = isFemale;
            runtime.Flow.Stage = CharCreationStage.SelectProvince;
            runtime.Flow.Overlay = CharCreationOverlayKind.None;
            runtime.ScrollAnim.UnrollStep = CharCreationLayout.ParchmentUnrollSteps - 1;
            return;
        }

        DissolveOutToBackdrop(() =>
        {
            runtime.Transitions.FadeBackdropOnly = true;
            runtime.Fade.StartFadeOut(() =>
            {
                runtime.Transitions.FadeBackdropOnly = false;
                runtime.Draft.Identity.IsFemale = isFemale;
                EnterTamrielPaletteUpload();
            });
        }, true);
    }

    /// <summary>Starts the optional <c>SCROLL.DFA</c> preamble animation when present in the archive.</summary>
    public void BeginGenericScrollIfAvailable()
    {
        if (renderer.Assets.GenericScrollDfaFrameCount > 0)
        {
            runtime.ScrollAnim.IsPlayingGenericScroll = true;
            runtime.ScrollAnim.GenericScrollFrame = 0;
            runtime.ScrollAnim.GenericScrollTimer = 0.0;
        }
        else runtime.ScrollAnim.IsPlayingGenericScroll = false;
    }

    /// <summary>Restores the wizard directly to a checkpoint stage and optional entry transition.</summary>
    public void RestoreCheckpointStage(
        CharCreationStage stage,
        CharacterCreationDraft sourceDraft,
        CharCreationOverlayKind overlay,
        int bioStep,
        bool beginEntryTransition,
        Action rollStatsIfUnrolled)
    {
        runtime.Draft.CopyFrom(sourceDraft);
        runtime.Flow.Stage = stage;
        runtime.Flow.Overlay = overlay;
        runtime.Sheet.BioStep = bioStep;
        runtime.Sheet.PendingAttrClickTimer = 0.0;
        runtime.Sheet.PendingAttrClickDelta = 0;
        runtime.ScrollAnim.IsPlayingGenericScroll = false;
        runtime.Transitions = default;
        runtime.Edit.NameCaret = runtime.Draft.Identity.Name.Length;
        runtime.Edit.CaretVisible = true;
        runtime.Edit.CaretBlinkTimer = 0.0;
        runtime.Edit.CaretBlinkCounter = 8;
        host.Dissolve.Cancel();
        runtime.Fade.Reset();

        if (stage == CharCreationStage.AllocateStats)
            rollStatsIfUnrolled();

        if (beginEntryTransition)
            BeginCheckpointEntryTransition(stage, overlay);
    }

    private void BeginCheckpointEntryTransition(CharCreationStage stage, CharCreationOverlayKind overlay)
    {
        if (stage == CharCreationStage.EnterName)
        {
            DissolveInFromBackdrop(() =>
            {
                runtime.Flow.Stage = CharCreationStage.EnterName;
                runtime.Flow.Overlay = CharCreationOverlayKind.None;
            });
        }
        else if (stage == CharCreationStage.SelectProvince && overlay == CharCreationOverlayKind.ProvinceIntro)
        {
            runtime.Flow.Stage = CharCreationStage.SelectGender;
            runtime.Flow.Overlay = CharCreationOverlayKind.None;
            runtime.Transitions.FadeBackdropOnly = true;
            runtime.Fade.StartFadeOut(() =>
            {
                runtime.Transitions.FadeBackdropOnly = false;
                EnterTamrielPaletteUpload();
            });
        }
        else if (stage == CharCreationStage.AllocateStats && overlay == CharCreationOverlayKind.StatsFirstTimeNote)
        {
            runtime.Flow.Overlay = CharCreationOverlayKind.None;
            runtime.Transitions.HideInitialMenuDuringFade = true;
            runtime.Fade.StartFadeIn(
                1,
                ClassicPaletteFade.FastFadeRetraces,
                () =>
                {
                    runtime.Transitions.HideInitialMenuDuringFade = false;
                    DissolveInFromBackdrop(() => runtime.Flow.Overlay = CharCreationOverlayKind.StatsFirstTimeNote);
                });
        }
    }

    private void EnterTamrielPaletteUpload()
    {
        runtime.Flow.Stage = CharCreationStage.SelectProvince;
        runtime.Flow.Overlay = CharCreationOverlayKind.None;
        runtime.ScrollAnim.UnrollStep = CharCreationLayout.ParchmentUnrollSteps - 1;
        runtime.ScrollAnim.UnrollTimer = 0.0;
        runtime.Transitions.HoldClearedPaletteVram = true;
        runtime.Fade.StartFadeIn(1, ClassicPaletteFade.FastFadeRetraces, StartTamrielSecondPaletteWait);
    }

    /// <summary>Delays <paramref name="retraces"/> VGA vertical retraces before invoking <paramref name="afterWait"/>.</summary>
    public void WaitRetraces(int retraces, Action afterWait, bool backdropOnly)
    {
        if (host.IsModernUiActive || retraces <= 0)
        {
            afterWait();
            return;
        }

        runtime.Transitions.FadeBackdropOnly = backdropOnly;
        runtime.Transitions.SecondPaletteWaitTimer = retraces / ClassicPaletteFade.VgaRetraceHz;
        runtime.Transitions.PendingAfterSecondPaletteWait = () =>
        {
            runtime.Transitions.FadeBackdropOnly = false;
            afterWait();
        };
    }

    private void StartTamrielSecondPaletteWait()
    {
        runtime.Transitions.SecondPaletteWaitTimer = ClassicPaletteFade.FastFadeRetraces / ClassicPaletteFade.VgaRetraceHz;
        runtime.Transitions.PendingAfterSecondPaletteWait = () =>
            DissolveInFromBackdrop(() => runtime.Flow.Overlay = CharCreationOverlayKind.ProvinceIntro);
    }

    private bool StepSecondPaletteWait(double delta)
    {
        if (runtime.Transitions.SecondPaletteWaitTimer <= 0.0)
            return false;

        runtime.Transitions.SecondPaletteWaitTimer -= Math.Max(0.0, delta);

        if (runtime.Transitions.SecondPaletteWaitTimer <= 1e-9)
        {
            runtime.Transitions.SecondPaletteWaitTimer = 0.0;
            runtime.Transitions.HoldClearedPaletteVram = false;
            var after = runtime.Transitions.PendingAfterSecondPaletteWait;
            runtime.Transitions.PendingAfterSecondPaletteWait = null;
            after?.Invoke();
        }

        return true;
    }

    private bool StepPendingAttrClick(double delta)
    {
        if (runtime.Sheet.PendingAttrClickTimer <= 0.0)
            return false;

        runtime.Sheet.PendingAttrClickTimer -= Math.Max(0.0, delta);

        if (runtime.Sheet.PendingAttrClickTimer <= 1e-9)
        {
            runtime.Sheet.PendingAttrClickTimer = 0.0;
            var clickDelta = runtime.Sheet.PendingAttrClickDelta;
            runtime.Sheet.PendingAttrClickDelta = 0;

            if (clickDelta > 0)
                runtime.Draft.TryIncrementAttribute(runtime.Sheet.SelectedAttr);
            else if (clickDelta < 0)
                runtime.Draft.TryDecrementAttribute(runtime.Sheet.SelectedAttr);
        }

        return true;
    }

    private void StepDissolve(double delta, bool clicked)
    {
        if (clicked || host.Controls.MenuAdvance.WasPressed || host.Controls.MenuConfirm.WasPressed)
        {
            if (clicked)
                runtime.Flow.AwaitingMouseRelease = true;

            host.Dissolve.Finish(host.Screen);
        }
        else host.Dissolve.Update(delta);

        if (!host.Dissolve.IsActive && runtime.Transitions.PendingAfterDissolve != null)
        {
            var next = runtime.Transitions.PendingAfterDissolve;
            runtime.Transitions.PendingAfterDissolve = null;
            next();
        }
    }

    private void UpdateGenericScrollPreamble(double delta, bool clicked)
    {
        var controls = host.Controls;
        var totalFrames = renderer.Assets.GenericScrollDfaFrameCount;

        if (totalFrames <= 0
            || clicked
            || controls.MenuAdvance.WasPressed
            || controls.MenuConfirm.WasPressed
            || controls.MenuCancel.WasPressed)
        {
            if (clicked)
                runtime.Flow.AwaitingMouseRelease = true;

            runtime.ScrollAnim.IsPlayingGenericScroll = false;
            return;
        }

        runtime.ScrollAnim.GenericScrollTimer += Math.Max(0.0, delta);

        while (runtime.ScrollAnim.GenericScrollTimer >= WorldClock.SecondsPerPitTick)
        {
            runtime.ScrollAnim.GenericScrollTimer -= WorldClock.SecondsPerPitTick;
            runtime.ScrollAnim.GenericScrollFrame++;

            if (runtime.ScrollAnim.GenericScrollFrame >= totalFrames)
            {
                runtime.ScrollAnim.IsPlayingGenericScroll = false;
                return;
            }
        }
    }

    private static int GetPaletteGroup(CharCreationStage stage) => stage switch
    {
        CharCreationStage.SelectProvince or CharCreationStage.RaceBio => 1,
        CharCreationStage.AllocateStats or CharCreationStage.SelectPortrait => 2,
        _ => 0,
    };
}
