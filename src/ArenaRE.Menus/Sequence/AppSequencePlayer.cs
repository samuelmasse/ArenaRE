namespace ArenaRE;

/// <summary>Drives Arena FLIC animations, dissolves, and VGA palette-fade slides on <see cref="ClassicFramebuffer"/>.</summary>
[App]
public class AppSequencePlayer(
    AppAssetCache assets,
    AppFramebuffer appFramebuffer,
    AppScreenDissolve dissolve,
    AppSequenceFlcStepper flcStepper)
{
    private const double VgaRetraceHz = ClassicPaletteFade.VgaRetraceHz;
    private const int FadeInRetraces =
        ClassicPaletteFade.ReadPaletteLeadRetraces + ClassicPaletteFade.DefaultFadeInSteps * ClassicPaletteFade.FastFadeRetraces;
    private const int FadeOutRetraces =
        ClassicPaletteFade.ReadPaletteLeadRetraces + ClassicPaletteFade.DefaultFadeOutSteps * ClassicPaletteFade.FastFadeRetraces;
    private const double FadeInDurationSeconds = FadeInRetraces / VgaRetraceHz;
    private const double FadeOutDurationSeconds = FadeOutRetraces / VgaRetraceHz;

    private readonly SequenceBuffers buffers = new();
    private IReadOnlyList<SequenceStep> steps = [];
    private SequencePlaybackState state;

    /// <summary>Gets whether all steps in the sequence have completed.</summary>
    public bool IsFinished => state.IsFinished;

    /// <summary>Gets the index of the active step.</summary>
    public int StepIndex => state.StepIndex;

    /// <summary>Gets whether the active slide has finished fading or dissolving in and is holding on screen.</summary>
    public bool IsHolding => state.Phase == SequenceStepPhase.Hold;

    /// <summary>Gets whether the sequence is currently running a palette fade or pixel dissolve transition.</summary>
    public bool IsTransitioning =>
        state.Phase is SequenceStepPhase.FadeIn or SequenceStepPhase.FadeOut or SequenceStepPhase.DissolveIn;

    /// <summary>Gets whether the final step in the sequence is currently fading out to black.</summary>
    public bool IsFadingOutFinalStep => state.Phase == SequenceStepPhase.FadeOut && state.StepIndex >= steps.Count - 1;

    /// <summary>Gets whether the active step is an FLIC movie waiting for its initial retrace presentation or playing frames.</summary>
    public bool IsActiveFlc => state.Phase is SequenceStepPhase.FlcFirstPresentWait or SequenceStepPhase.FlcPlaying;

    /// <summary>Gets whether an FLIC movie is actively stepping PIT-paced frames.</summary>
    public bool IsPlayingFlcFrames => state.Phase == SequenceStepPhase.FlcPlaying;

    /// <summary>Gets the PIT tick delay per frame of the active FLIC movie.</summary>
    public int CurrentFlcFrameDelayTicks => Math.Max(1, state.Flc.FrameDelayTicks);

    /// <summary>Returns and clears the accumulated PIT ticks waited across played FLIC movie frames.</summary>
    public uint ConsumeElapsedFlcPitTicks() => flcStepper.ConsumeElapsedPitTicks();

    /// <summary>Starts playing <paramref name="sequenceSteps"/> from step 0.</summary>
    public void Start(IReadOnlyList<SequenceStep> sequenceSteps) => Start(sequenceSteps, false);

    /// <summary>Starts playing <paramref name="sequenceSteps"/> from step 0 with optional FLIC backdrop preservation.</summary>
    public void Start(IReadOnlyList<SequenceStep> sequenceSteps, bool preserveFlcBackdrop)
    {
        steps = sequenceSteps;
        state = new() { StepIndex = -1, PreserveFlcBackdrop = preserveFlcBackdrop };
        dissolve.Cancel();
        var screen = appFramebuffer.Screen;

        if (!preserveFlcBackdrop || steps.Count == 0 || steps[0].Kind != SequenceStepKind.FlcMovie)
        {
            screen.Clear(0);
            screen.SetPaletteBlack();
        }

        AdvanceStep();
    }

    /// <summary>Advances the active FLIC, pixel dissolve, or slide timer by <paramref name="delta"/> seconds.</summary>
    public void Update(double delta)
    {
        if (state.IsFinished || state.StepIndex >= steps.Count)
            return;

        var remaining = Math.Max(0.0, delta);

        for (var guard = 0; guard < 16 && !state.IsFinished && state.StepIndex < steps.Count; guard++)
        {
            var carry = StepActivePhase(remaining);

            if (carry <= 1e-12)
                break;

            remaining = carry;
        }
    }

    /// <summary>Skips the current movie or slide cleanly, preserving final pixels and palette for subsequent dissolves.</summary>
    public void SkipCurrentStep() => SkipCurrentStep(false);

    /// <summary>Skips the current movie or slide, optionally bypassing classic exit fades.</summary>
    public void SkipCurrentStep(bool instantSkip)
    {
        if (state.IsFinished)
            return;

        if ((state.Phase is SequenceStepPhase.FlcFirstPresentWait or SequenceStepPhase.FlcPlaying) && state.Flc.Decoder != null)
        {
            if (!instantSkip && steps[state.StepIndex].FadeOut)
            {
                BeginFadeOut();
                return;
            }

            flcStepper.SkipToEnd(ref state);
        }
        else if (state.Phase == SequenceStepPhase.DissolveIn)
        {
            dissolve.Finish(appFramebuffer.Screen);
            state.Timer = 0.0;
            state.Phase = SequenceStepPhase.Hold;
            return;
        }
        else if (state.Phase == SequenceStepPhase.FadeIn)
        {
            appFramebuffer.Screen.SetPaletteRgb6(buffers.TargetPalette);
            state.Timer = 0.0;
            state.Phase = SequenceStepPhase.Hold;
            return;
        }
        else if (state.Phase == SequenceStepPhase.Hold && !instantSkip && steps[state.StepIndex].FadeOut)
        {
            BeginFadeOut();
            return;
        }
        else if (state.Phase == SequenceStepPhase.FadeOut)
        {
            appFramebuffer.Screen.SetPaletteBlack();
        }

        AdvanceStep();
    }

    private double StepActivePhase(double remaining) => state.Phase switch
    {
        SequenceStepPhase.FlcFirstPresentWait => StepFlcWait(remaining),
        SequenceStepPhase.FlcPlaying => StepFlcPlaying(remaining),
        SequenceStepPhase.DissolveIn => UpdateDissolveIn(remaining),
        SequenceStepPhase.FadeIn => UpdateFadeIn(remaining),
        SequenceStepPhase.Hold => UpdateHold(remaining),
        SequenceStepPhase.FadeOut => UpdateFadeOut(remaining),
        _ => 0.0,
    };

    private double StepFlcWait(double remaining)
    {
        var excess = flcStepper.UpdateFirstPresentWait(remaining, ref state, out var done);

        if (done)
            FinishCurrentFlcStep();

        return excess;
    }

    private double StepFlcPlaying(double remaining)
    {
        var excess = flcStepper.UpdatePlaying(remaining, ref state, out var done);

        if (done)
            FinishCurrentFlcStep();

        return excess;
    }

    private void FinishCurrentFlcStep()
    {
        if (steps[state.StepIndex].FadeOut)
            BeginFadeOut();
        else AdvanceStep();
    }

    private void AdvanceStep()
    {
        state.StepIndex++;
        state.Flc.Decoder = null;
        state.Timer = 0.0;
        dissolve.Cancel();

        if (state.StepIndex >= steps.Count)
        {
            state.IsFinished = true;
            return;
        }

        var step = steps[state.StepIndex];

        if (step.Kind == SequenceStepKind.FlcMovie)
        {
            if (!flcStepper.TryBegin(step.AssetName, ref state))
                AdvanceStep();
        }
        else BeginImageStep(step);
    }

    private void BeginImageStep(SequenceStep step)
    {
        var image = assets.TryGetImage(step.AssetName);

        if (image == null)
        {
            AdvanceStep();
            return;
        }

        var screen = appFramebuffer.Screen;
        state.HoldDuration = Math.Max(0.25, step.HoldRetraces / VgaRetraceHz);
        state.Timer = 0.0;

        if (step.DissolveIn)
        {
            BeginDissolveImageStep(screen, image);
            return;
        }

        screen.DrawImage(image);

        if (image.Palette != null)
            image.Palette.Rgb6.CopyTo(buffers.TargetPalette);
        else screen.CopyCurrentPaletteRgb6(buffers.TargetPalette);

        if (step.FadeIn)
        {
            screen.SetPaletteBlack();
            state.Timer = 0.0;
            state.Phase = SequenceStepPhase.FadeIn;
        }
        else
        {
            screen.SetPaletteRgb6(buffers.TargetPalette);
            state.Phase = SequenceStepPhase.Hold;
        }
    }

    private void BeginDissolveImageStep(ClassicFramebuffer screen, ImgGraphic image)
    {
        screen.Pixels.CopyTo(buffers.DissolveSource);
        AppScreenDissolve.PrepareImageTarget(buffers.DissolveSource, image, buffers.DissolveTarget);

        if (image.Palette != null)
        {
            image.Palette.Rgb6.CopyTo(buffers.TargetPalette);
            screen.SetPaletteRgb6(buffers.TargetPalette);
        }
        else screen.CopyCurrentPaletteRgb6(buffers.TargetPalette);

        dissolve.Start(buffers.DissolveSource, buffers.DissolveTarget);
        dissolve.ApplyTo(screen);
        state.Phase = SequenceStepPhase.DissolveIn;
    }

    private double UpdateDissolveIn(double delta)
    {
        var done = dissolve.Update(delta);
        dissolve.ApplyTo(appFramebuffer.Screen);

        if (done)
        {
            state.Timer = 0.0;
            state.Phase = SequenceStepPhase.Hold;
            return dissolve.OverflowSeconds;
        }

        return 0.0;
    }

    private double UpdateFadeIn(double delta)
    {
        state.Timer += delta;
        ClassicPaletteFade.BuildQuantizedPaletteAtTimeRgb6(
            buffers.BlackPalette, buffers.TargetPalette, state.Timer, ClassicPaletteFade.DefaultFadeInSteps, buffers.WorkPalette);
        appFramebuffer.Screen.SetPaletteRgb6(buffers.WorkPalette);

        if (state.Timer + 1e-9 >= FadeInDurationSeconds)
        {
            var excess = Math.Max(0.0, state.Timer - FadeInDurationSeconds);
            appFramebuffer.Screen.SetPaletteRgb6(buffers.TargetPalette);
            state.Timer = 0.0;
            state.Phase = SequenceStepPhase.Hold;
            return excess;
        }

        return 0.0;
    }

    private double UpdateHold(double delta)
    {
        state.Timer += delta;

        if (state.Timer + 1e-9 < state.HoldDuration)
            return 0.0;

        var excess = Math.Max(0.0, state.Timer - state.HoldDuration);

        if (steps[state.StepIndex].FadeOut)
            BeginFadeOut();
        else AdvanceStep();

        return excess;
    }

    private void BeginFadeOut()
    {
        appFramebuffer.Screen.CopyCurrentPaletteRgb6(buffers.StartPalette);
        state.Timer = 0.0;
        state.Phase = SequenceStepPhase.FadeOut;
    }

    private double UpdateFadeOut(double delta)
    {
        state.Timer += delta;
        ClassicPaletteFade.BuildQuantizedPaletteAtTimeRgb6(
            buffers.StartPalette, buffers.BlackPalette, state.Timer, ClassicPaletteFade.DefaultFadeOutSteps, buffers.WorkPalette);
        appFramebuffer.Screen.SetPaletteRgb6(buffers.WorkPalette);

        if (state.Timer + 1e-9 >= FadeOutDurationSeconds)
        {
            var excess = Math.Max(0.0, state.Timer - FadeOutDurationSeconds);
            appFramebuffer.Screen.SetPaletteBlack();
            AdvanceStep();
            return excess;
        }

        return 0.0;
    }
}
