namespace ArenaRE;

/// <summary>Quantized 6-bit VGA DAC palette fade-in, fade-out, timed hold, and split-DAC upload timer.</summary>
public class ClassicPaletteFade
{
    /// <summary>Nominal VGA Mode 13h vertical retrace frequency in Hz.</summary>
    public const double VgaRetraceHz = 70.0;

    /// <summary>VGA vertical retraces per full 256-color DAC upload.</summary>
    public const int FastFadeRetraces = 3;

    /// <summary>VGA vertical retraces consumed by reading the live palette before multi-step fades.</summary>
    public const int ReadPaletteLeadRetraces = 3;

    /// <summary>Default fade-in step count (12 steps).</summary>
    public const int DefaultFadeInSteps = 12;

    /// <summary>Default fade-out step count (8 steps).</summary>
    public const int DefaultFadeOutSteps = 8;

    /// <summary>Window-open fade-in step count (6 steps).</summary>
    public const int WindowFadeSteps = 6;

    /// <summary>Duration per quantized 256-color DAC upload step at 70 Hz.</summary>
    public const double StepDurationSeconds = FastFadeRetraces / VgaRetraceHz;

    private const double RetraceEpsilonSeconds = 1e-9;

    private readonly byte[] fadedRgba8 = new byte[ArenaPalette.ColorCount * 4];
    private readonly byte[] directFromRgb6 = new byte[ArenaPalette.RawByteCount];
    private readonly byte[] directToRgb6 = new byte[ArenaPalette.RawByteCount];
    private readonly byte[] directWorkRgb6 = new byte[ArenaPalette.RawByteCount];
    private ClassicPaletteFadeState state = new()
    {
        ActiveRetracesPerStep = FastFadeRetraces,
        ActiveStepDurationSeconds = StepDurationSeconds,
    };
    private Action? onFadeComplete;

    /// <summary>Gets whether a fade-in, fade-out, timed hold, or split-DAC direct upload animation is active.</summary>
    public bool IsFading => state.Mode is ClassicPaletteFadeMode.FadeIn
        or ClassicPaletteFadeMode.FadeOut
        or ClassicPaletteFadeMode.TimedBlackHold
        or ClassicPaletteFadeMode.TimedFullHold
        or ClassicPaletteFadeMode.DirectUpload;

    /// <summary>Gets whether a palette fade-in is currently active.</summary>
    public bool IsFadingIn => state.Mode == ClassicPaletteFadeMode.FadeIn;

    /// <summary>Gets whether the palette is in a timed full-brightness hold.</summary>
    public bool IsFullHold => state.Mode == ClassicPaletteFadeMode.TimedFullHold;

    /// <summary>Gets whether the screen is fading out to black or holding black.</summary>
    public bool IsFadingOut => state.Mode is ClassicPaletteFadeMode.FadeOut
        or ClassicPaletteFadeMode.HoldBlack
        or ClassicPaletteFadeMode.TimedBlackHold;

    /// <summary>Gets whether the screen is currently holding pure black.</summary>
    public bool IsBlackHold => state.Mode is ClassicPaletteFadeMode.TimedBlackHold or ClassicPaletteFadeMode.HoldBlack;

    /// <summary>Gets the total quantized step count of the active fade.</summary>
    public int TotalSteps => state.TotalSteps;

    /// <summary>Gets the current quantized brightness step.</summary>
    public int CurrentStep => state.CurrentStep;

    /// <summary>Gets the duration in seconds of each quantized DAC step for the active fade.</summary>
    public double ActiveStepDurationSeconds => state.ActiveStepDurationSeconds;

    /// <summary>Gets the total duration in seconds of the active fade.</summary>
    public double TotalDurationSeconds => state.Mode is ClassicPaletteFadeMode.TimedBlackHold or ClassicPaletteFadeMode.TimedFullHold
        ? state.TotalSteps * state.ActiveStepDurationSeconds
        : state.Mode == ClassicPaletteFadeMode.DirectUpload
            ? FastFadeRetraces / VgaRetraceHz
            : ClassicPaletteFadeMath.GetTotalRetraces(state.TotalSteps, state.ActiveRetracesPerStep) / VgaRetraceHz;

    /// <summary>Gets any sub-frame time in seconds carried past the completion of the last fade.</summary>
    public double OverflowSeconds => state.OverflowSeconds;

    /// <summary>Returns the exact total 70 Hz VGA retraces for a <paramref name="steps"/>-step fade.</summary>
    public static int GetTotalRetraces(int steps, int retracesPerStep) =>
        ClassicPaletteFadeMath.GetTotalRetraces(steps, retracesPerStep);

    /// <summary>Computes the quantized fade step index at <paramref name="elapsedSeconds"/>.</summary>
    public static int ComputeFadeStepIndex(double elapsedSeconds, int steps) =>
        ClassicPaletteFadeMath.ComputeFadeStepIndex(elapsedSeconds, steps);

    /// <summary>Computes the 768-byte 6-bit VGA DAC palette at <paramref name="elapsedSeconds"/>.</summary>
    public static void BuildQuantizedPaletteAtTimeRgb6(
        ReadOnlySpan<byte> startRgb6, ReadOnlySpan<byte> targetRgb6, double elapsedSeconds, int steps, Span<byte> destinationRgb6) =>
        ClassicPaletteFadeMath.BuildQuantizedPaletteAtTimeRgb6(startRgb6, targetRgb6, elapsedSeconds, steps, destinationRgb6);

    /// <summary>Computes a quantized 6-bit RGB palette from <paramref name="startRgb6"/> to <paramref name="targetRgb6"/>.</summary>
    public static void BuildQuantizedPaletteRgb6(
        ReadOnlySpan<byte> startRgb6, ReadOnlySpan<byte> targetRgb6, int stepIndex, int steps, Span<byte> destinationRgb6) =>
        ClassicPaletteFadeMath.BuildQuantizedPaletteRgb6(startRgb6, targetRgb6, stepIndex, steps, destinationRgb6);

    /// <summary>Computes an RGBA8 palette scaled from black to <paramref name="sourceRgb6"/>.</summary>
    public static void BuildQuantizedFadedRgba8(
        ReadOnlySpan<byte> sourceRgb6, int step, int steps, Span<byte> destinationRgba8) =>
        ClassicPaletteFadeMath.BuildQuantizedFadedRgba8(sourceRgb6, step, steps, destinationRgba8);

    /// <summary>Computes an RGBA8 palette interpolating from <paramref name="startRgb6"/> to <paramref name="targetRgb6"/>.</summary>
    public static void BuildQuantizedFadedRgba8(
        ReadOnlySpan<byte> startRgb6, ReadOnlySpan<byte> targetRgb6, int stepIndex, int steps, Span<byte> destinationRgba8) =>
        ClassicPaletteFadeMath.BuildQuantizedFadedRgba8(startRgb6, targetRgb6, stepIndex, steps, destinationRgba8);

    /// <summary>Starts fading in using default 12 steps at 3 retraces per step.</summary>
    public void StartFadeIn() => StartFadeIn(DefaultFadeInSteps, FastFadeRetraces, null);

    /// <summary>Starts a fade-in paced over <paramref name="retraces"/> retraces (1 retrace per step).</summary>
    public void StartFadeIn(int retraces) => StartFadeIn(retraces, 1, null);

    /// <summary>Starts a quantized fade-in over <paramref name="steps"/> steps at <paramref name="retracesPerStep"/>.</summary>
    public void StartFadeIn(int steps, int retracesPerStep) => StartFadeIn(steps, retracesPerStep, null);

    /// <summary>Starts a quantized fade-in with an optional completion callback.</summary>
    public void StartFadeIn(int steps, int retracesPerStep, Action? onComplete)
    {
        var rps = Math.Max(1, retracesPerStep);
        state = new()
        {
            Mode = ClassicPaletteFadeMode.FadeIn,
            TotalSteps = Math.Max(1, steps),
            ActiveRetracesPerStep = rps,
            ActiveStepDurationSeconds = rps / VgaRetraceHz,
        };
        onFadeComplete = onComplete;
    }

    /// <summary>Holds pure black for <paramref name="retraces"/> 70 Hz retraces.</summary>
    public void StartBlackHold(int retraces) => StartBlackHold(retraces, null);

    /// <summary>Holds pure black for <paramref name="retraces"/> 70 Hz retraces, then invokes <paramref name="onComplete"/>.</summary>
    public void StartBlackHold(int retraces, Action? onComplete)
    {
        state = new()
        {
            Mode = ClassicPaletteFadeMode.TimedBlackHold,
            TotalSteps = Math.Max(1, retraces),
            ActiveRetracesPerStep = 1,
            ActiveStepDurationSeconds = 1.0 / VgaRetraceHz,
        };
        onFadeComplete = onComplete;
    }

    /// <summary>Holds full brightness for <paramref name="retraces"/> 70 Hz retraces.</summary>
    public void StartFullHold(int retraces) => StartFullHold(retraces, null);

    /// <summary>Holds full brightness for <paramref name="retraces"/> 70 Hz retraces, then invokes <paramref name="onComplete"/>.</summary>
    public void StartFullHold(int retraces, Action? onComplete)
    {
        var clamped = Math.Max(1, retraces);
        state = new()
        {
            Mode = ClassicPaletteFadeMode.TimedFullHold,
            TotalSteps = clamped,
            CurrentStep = clamped,
            ActiveRetracesPerStep = 1,
            ActiveStepDurationSeconds = 1.0 / VgaRetraceHz,
        };
        onFadeComplete = onComplete;
    }

    /// <summary>Performs a 3-retrace split-DAC upload from <paramref name="fromRgb6"/> to <paramref name="toRgb6"/>.</summary>
    public void StartDirectUpload(ReadOnlySpan<byte> fromRgb6, ReadOnlySpan<byte> toRgb6) =>
        StartDirectUpload(fromRgb6, toRgb6, null);

    /// <summary>Performs a 3-retrace split-DAC upload from <paramref name="fromRgb6"/> to <paramref name="toRgb6"/>.</summary>
    public void StartDirectUpload(ReadOnlySpan<byte> fromRgb6, ReadOnlySpan<byte> toRgb6, Action? onComplete)
    {
        fromRgb6[..ArenaPalette.RawByteCount].CopyTo(directFromRgb6);
        toRgb6[..ArenaPalette.RawByteCount].CopyTo(directToRgb6);
        state = new()
        {
            Mode = ClassicPaletteFadeMode.DirectUpload,
            TotalSteps = 1,
            ActiveRetracesPerStep = FastFadeRetraces,
            ActiveStepDurationSeconds = FastFadeRetraces / VgaRetraceHz,
        };
        onFadeComplete = onComplete;
    }

    /// <summary>Starts fading out to black using default 8 steps at 3 retraces per step.</summary>
    public void StartFadeOut(Action onComplete) => StartFadeOut(onComplete, DefaultFadeOutSteps, FastFadeRetraces);

    /// <summary>Starts fading out to black over <paramref name="retraces"/> retraces.</summary>
    public void StartFadeOut(Action onComplete, int retraces) => StartFadeOut(onComplete, retraces, 1);

    /// <summary>Starts a quantized fade-out over <paramref name="steps"/> steps at <paramref name="retracesPerStep"/>.</summary>
    public void StartFadeOut(Action onComplete, int steps, int retracesPerStep)
    {
        if (state.Mode is ClassicPaletteFadeMode.FadeOut
            or ClassicPaletteFadeMode.HoldBlack
            or ClassicPaletteFadeMode.TimedBlackHold)
        {
            return;
        }

        var clampedSteps = Math.Max(1, steps);
        var rps = Math.Max(1, retracesPerStep);
        state = new()
        {
            Mode = ClassicPaletteFadeMode.FadeOut,
            TotalSteps = clampedSteps,
            CurrentStep = clampedSteps,
            ActiveRetracesPerStep = rps,
            ActiveStepDurationSeconds = rps / VgaRetraceHz,
        };
        onFadeComplete = onComplete;
    }

    /// <summary>Immediately clears any active fade and restores full brightness.</summary>
    public void Reset()
    {
        state = new()
        {
            Mode = ClassicPaletteFadeMode.Idle,
            ActiveRetracesPerStep = FastFadeRetraces,
            ActiveStepDurationSeconds = StepDurationSeconds,
        };
        onFadeComplete = null;
    }

    /// <summary>Advances the quantized VGA DAC fade timer by <paramref name="delta"/> seconds.</summary>
    public void Update(double delta)
    {
        if (state.Mode is ClassicPaletteFadeMode.Idle or ClassicPaletteFadeMode.HoldBlack)
            return;

        state.ElapsedSeconds += Math.Max(0.0, delta);
        var totalDuration = TotalDurationSeconds;

        if (state.ElapsedSeconds + RetraceEpsilonSeconds >= totalDuration)
        {
            CompleteActiveFade(totalDuration);
            return;
        }

        if (state.Mode == ClassicPaletteFadeMode.TimedFullHold)
        {
            state.CurrentStep = state.TotalSteps;
            return;
        }

        if (state.Mode == ClassicPaletteFadeMode.TimedBlackHold)
        {
            state.CurrentStep = 0;
            return;
        }

        var uploadLeadSeconds = state.ActiveRetracesPerStep >= FastFadeRetraces
            ? (state.ActiveRetracesPerStep - 1) / VgaRetraceHz
            : 0.0;
        var elapsedStep = Math.Clamp(
            (int)((state.ElapsedSeconds + uploadLeadSeconds + RetraceEpsilonSeconds) / state.ActiveStepDurationSeconds),
            0,
            state.TotalSteps);
        state.CurrentStep = state.Mode == ClassicPaletteFadeMode.FadeIn ? elapsedStep : state.TotalSteps - elapsedStep;
    }

    /// <summary>Resolves the active 1024-byte RGBA8 presentation palette for <paramref name="framebuffer"/>.</summary>
    public ReadOnlySpan<byte> ResolvePaletteRgba8(ClassicFramebuffer framebuffer)
    {
        if (state.Mode is ClassicPaletteFadeMode.Idle or ClassicPaletteFadeMode.TimedFullHold)
            return framebuffer.PaletteRgba8;

        if (state.Mode == ClassicPaletteFadeMode.DirectUpload)
        {
            ClassicPaletteFadeMath.BuildQuantizedPaletteAtTimeRgb6(
                directFromRgb6, directToRgb6, state.ElapsedSeconds, 1, directWorkRgb6);
            ClassicPaletteFadeMath.ExpandRgb6ToRgba8(directWorkRgb6, fadedRgba8);
            return fadedRgba8;
        }

        if (state.Mode is ClassicPaletteFadeMode.TimedBlackHold or ClassicPaletteFadeMode.HoldBlack)
            ClassicPaletteFadeMath.BuildFadeOutRgba8(framebuffer.PaletteRgb6, state.TotalSteps, Math.Max(1, state.TotalSteps), fadedRgba8);
        else if (state.ActiveRetracesPerStep == FastFadeRetraces)
        {
            ClassicPaletteFadeMath.BuildSplitUploadRgba8(
                framebuffer.PaletteRgb6, state.Mode == ClassicPaletteFadeMode.FadeOut, state.ElapsedSeconds, state.TotalSteps, fadedRgba8);
        }
        else if (state.Mode == ClassicPaletteFadeMode.FadeOut)
        {
            ClassicPaletteFadeMath.BuildFadeOutRgba8(
                framebuffer.PaletteRgb6, state.TotalSteps - state.CurrentStep, state.TotalSteps, fadedRgba8);
        }
        else ClassicPaletteFadeMath.BuildQuantizedFadedRgba8(framebuffer.PaletteRgb6, state.CurrentStep, state.TotalSteps, fadedRgba8);

        return fadedRgba8;
    }

    private void CompleteActiveFade(double totalDuration)
    {
        state.OverflowSeconds = Math.Max(0.0, state.ElapsedSeconds - totalDuration);

        if (state.Mode is ClassicPaletteFadeMode.FadeIn
            or ClassicPaletteFadeMode.TimedFullHold
            or ClassicPaletteFadeMode.DirectUpload)
        {
            state.CurrentStep = state.TotalSteps;
            state.Mode = ClassicPaletteFadeMode.Idle;
        }
        else
        {
            state.CurrentStep = 0;
            state.Mode = ClassicPaletteFadeMode.HoldBlack;
        }

        var callback = onFadeComplete;
        onFadeComplete = null;
        callback?.Invoke();
    }
}
