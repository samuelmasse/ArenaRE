namespace ArenaRE;

/// <summary>Pure quantized 6-bit VGA DAC palette interpolation and 3-pass split-upload arithmetic.</summary>
public static class ClassicPaletteFadeMath
{
    private const double RetraceEpsilonSeconds = 1e-9;

    /// <summary>Returns the exact total 70 Hz VGA retraces for a <paramref name="steps"/>-step fade.</summary>
    public static int GetTotalRetraces(int steps, int retracesPerStep)
    {
        var clampedSteps = Math.Max(1, steps);
        var clampedRps = Math.Max(1, retracesPerStep);
        var lead = clampedRps == ClassicPaletteFade.FastFadeRetraces && clampedSteps >= 2
            ? ClassicPaletteFade.ReadPaletteLeadRetraces
            : 0;
        return lead + clampedSteps * clampedRps;
    }

    /// <summary>Computes the quantized fade step index at <paramref name="elapsedSeconds"/>.</summary>
    public static int ComputeFadeStepIndex(double elapsedSeconds, int steps)
    {
        var clampedSteps = Math.Max(1, steps);
        var lead = (ClassicPaletteFade.FastFadeRetraces - 1) / ClassicPaletteFade.VgaRetraceHz;
        var raw = (int)((Math.Max(0.0, elapsedSeconds) + lead + RetraceEpsilonSeconds) / ClassicPaletteFade.StepDurationSeconds);
        return Math.Clamp(raw, 0, clampedSteps);
    }

    /// <summary>Computes the 768-byte 6-bit VGA DAC palette at <paramref name="elapsedSeconds"/> with split-DAC upload.</summary>
    public static void BuildQuantizedPaletteAtTimeRgb6(
        ReadOnlySpan<byte> startRgb6,
        ReadOnlySpan<byte> targetRgb6,
        double elapsedSeconds,
        int steps,
        Span<byte> destinationRgb6)
    {
        var clampedSteps = Math.Max(1, steps);
        var leadRetraces = clampedSteps >= 2 ? ClassicPaletteFade.ReadPaletteLeadRetraces : 0;
        var totalRetraces = leadRetraces + clampedSteps * ClassicPaletteFade.FastFadeRetraces;
        var retraceIdx = (int)Math.Floor((Math.Max(0.0, elapsedSeconds) + RetraceEpsilonSeconds) * ClassicPaletteFade.VgaRetraceHz);

        if (retraceIdx >= totalRetraces)
        {
            targetRgb6[..ArenaPalette.RawByteCount].CopyTo(destinationRgb6);
            return;
        }

        if (retraceIdx < leadRetraces)
        {
            startRgb6[..ArenaPalette.RawByteCount].CopyTo(destinationRgb6);
            return;
        }

        var uploadRetrace = retraceIdx - leadRetraces;
        var uploadIdx = uploadRetrace / ClassicPaletteFade.FastFadeRetraces;
        var subRetrace = uploadRetrace % ClassicPaletteFade.FastFadeRetraces;
        var cutoffColor = subRetrace == 0 ? 0 : subRetrace == 1 ? 85 : 171;
        var prevStep = uploadIdx;
        var nextStep = uploadIdx + 1;

        for (var colorIdx = 0; colorIdx < ArenaPalette.ColorCount; colorIdx++)
        {
            var step = colorIdx < cutoffColor ? nextStep : prevStep;
            var off = colorIdx * 3;
            destinationRgb6[off] = InterpolateChannel6(startRgb6[off], targetRgb6[off], step, clampedSteps);
            destinationRgb6[off + 1] = InterpolateChannel6(startRgb6[off + 1], targetRgb6[off + 1], step, clampedSteps);
            destinationRgb6[off + 2] = InterpolateChannel6(startRgb6[off + 2], targetRgb6[off + 2], step, clampedSteps);
        }
    }

    /// <summary>Builds an RGBA8 palette for a split-DAC fade-in or fade-out at <paramref name="elapsedSeconds"/>.</summary>
    public static void BuildSplitUploadRgba8(
        ReadOnlySpan<byte> sourceRgb6,
        bool isFadeOut,
        double elapsedSeconds,
        int steps,
        Span<byte> destinationRgba8)
    {
        var clampedSteps = Math.Max(1, steps);
        var leadRetraces = clampedSteps >= 2 ? ClassicPaletteFade.ReadPaletteLeadRetraces : 0;
        var totalRetraces = leadRetraces + clampedSteps * ClassicPaletteFade.FastFadeRetraces;
        var retraceIdx = Math.Clamp(
            (int)Math.Floor((Math.Max(0.0, elapsedSeconds) + RetraceEpsilonSeconds) * ClassicPaletteFade.VgaRetraceHz),
            0,
            totalRetraces);

        if (retraceIdx >= totalRetraces)
        {
            if (isFadeOut)
                BuildFadeOutRgba8(sourceRgb6, clampedSteps, clampedSteps, destinationRgba8);
            else
                BuildQuantizedFadedRgba8(sourceRgb6, clampedSteps, clampedSteps, destinationRgba8);

            return;
        }

        if (retraceIdx < leadRetraces)
        {
            if (isFadeOut)
                BuildFadeOutRgba8(sourceRgb6, 0, clampedSteps, destinationRgba8);
            else BuildQuantizedFadedRgba8(sourceRgb6, 0, clampedSteps, destinationRgba8);

            return;
        }

        var uploadRetrace = retraceIdx - leadRetraces;
        var uploadIdx = uploadRetrace / ClassicPaletteFade.FastFadeRetraces;
        var subRetrace = uploadRetrace % ClassicPaletteFade.FastFadeRetraces;
        var cutoffColor = subRetrace == 0 ? 0 : subRetrace == 1 ? 85 : 171;
        WriteSplitUploadColors(sourceRgb6, isFadeOut, uploadIdx, uploadIdx + 1, cutoffColor, clampedSteps, destinationRgba8);
    }

    /// <summary>Computes a quantized 6-bit RGB palette interpolated between two source palettes.</summary>
    public static void BuildQuantizedPaletteRgb6(
        ReadOnlySpan<byte> startRgb6,
        ReadOnlySpan<byte> targetRgb6,
        int stepIndex,
        int steps,
        Span<byte> destinationRgb6)
    {
        var clampedSteps = Math.Max(1, steps);
        var clampedStep = steps <= 1 ? clampedSteps : Math.Clamp(stepIndex, 0, clampedSteps);

        for (var i = 0; i < ArenaPalette.RawByteCount; i++)
            destinationRgb6[i] = InterpolateChannel6(startRgb6[i], targetRgb6[i], clampedStep, clampedSteps);
    }

    /// <summary>Computes an RGBA8 palette faded from pure black to <paramref name="sourceRgb6"/>.</summary>
    public static void BuildQuantizedFadedRgba8(
        ReadOnlySpan<byte> sourceRgb6, int step, int steps, Span<byte> destinationRgba8)
    {
        var clampedSteps = Math.Max(1, steps);
        var clampedStep = Math.Clamp(step, 0, clampedSteps);

        for (var colorIdx = 0; colorIdx < ArenaPalette.ColorCount; colorIdx++)
        {
            var src = colorIdx * 3;
            var dst = colorIdx * 4;
            destinationRgba8[dst] = ArenaPalette.Expand6To8(InterpolateChannel6(0, sourceRgb6[src], clampedStep, clampedSteps));
            destinationRgba8[dst + 1] = ArenaPalette.Expand6To8(InterpolateChannel6(0, sourceRgb6[src + 1], clampedStep, clampedSteps));
            destinationRgba8[dst + 2] = ArenaPalette.Expand6To8(InterpolateChannel6(0, sourceRgb6[src + 2], clampedStep, clampedSteps));
            destinationRgba8[dst + 3] = 255;
        }
    }

    /// <summary>Computes an RGBA8 palette interpolating from <paramref name="startRgb6"/> to <paramref name="targetRgb6"/>.</summary>
    public static void BuildQuantizedFadedRgba8(
        ReadOnlySpan<byte> startRgb6,
        ReadOnlySpan<byte> targetRgb6,
        int stepIndex,
        int steps,
        Span<byte> destinationRgba8)
    {
        var clampedSteps = Math.Max(1, steps);
        var clampedStep = steps <= 1 ? clampedSteps : Math.Clamp(stepIndex, 0, clampedSteps);

        for (var colorIdx = 0; colorIdx < ArenaPalette.ColorCount; colorIdx++)
        {
            var src = colorIdx * 3;
            var dst = colorIdx * 4;
            destinationRgba8[dst] = ArenaPalette.Expand6To8(
                InterpolateChannel6(startRgb6[src], targetRgb6[src], clampedStep, clampedSteps));
            destinationRgba8[dst + 1] = ArenaPalette.Expand6To8(
                InterpolateChannel6(startRgb6[src + 1], targetRgb6[src + 1], clampedStep, clampedSteps));
            destinationRgba8[dst + 2] = ArenaPalette.Expand6To8(
                InterpolateChannel6(startRgb6[src + 2], targetRgb6[src + 2], clampedStep, clampedSteps));
            destinationRgba8[dst + 3] = 255;
        }
    }

    /// <summary>Computes an RGBA8 palette faded from <paramref name="startRgb6"/> down to black.</summary>
    public static void BuildFadeOutRgba8(
        ReadOnlySpan<byte> startRgb6, int elapsedStep, int steps, Span<byte> destinationRgba8)
    {
        var clampedSteps = Math.Max(1, steps);
        var clampedStep = Math.Clamp(elapsedStep, 0, clampedSteps);

        for (var colorIdx = 0; colorIdx < ArenaPalette.ColorCount; colorIdx++)
        {
            var src = colorIdx * 3;
            var dst = colorIdx * 4;
            destinationRgba8[dst] = ArenaPalette.Expand6To8(InterpolateChannel6(startRgb6[src], 0, clampedStep, clampedSteps));
            destinationRgba8[dst + 1] = ArenaPalette.Expand6To8(InterpolateChannel6(startRgb6[src + 1], 0, clampedStep, clampedSteps));
            destinationRgba8[dst + 2] = ArenaPalette.Expand6To8(InterpolateChannel6(startRgb6[src + 2], 0, clampedStep, clampedSteps));
            destinationRgba8[dst + 3] = 255;
        }
    }

    /// <summary>Expands a 768-byte 6-bit RGB palette into a 1024-byte opaque RGBA8 palette.</summary>
    public static void ExpandRgb6ToRgba8(ReadOnlySpan<byte> rgb6, Span<byte> rgba8)
    {
        for (var i = 0; i < ArenaPalette.ColorCount; i++)
        {
            var src = i * 3;
            var dst = i * 4;
            rgba8[dst] = ArenaPalette.Expand6To8(rgb6[src]);
            rgba8[dst + 1] = ArenaPalette.Expand6To8(rgb6[src + 1]);
            rgba8[dst + 2] = ArenaPalette.Expand6To8(rgb6[src + 2]);
            rgba8[dst + 3] = 255;
        }
    }

    private static void WriteSplitUploadColors(
        ReadOnlySpan<byte> sourceRgb6,
        bool isFadeOut,
        int prevStep,
        int nextStep,
        int cutoffColor,
        int clampedSteps,
        Span<byte> destinationRgba8)
    {
        for (var colorIdx = 0; colorIdx < ArenaPalette.ColorCount; colorIdx++)
        {
            var step = colorIdx < cutoffColor ? nextStep : prevStep;
            var src = colorIdx * 3;
            var dst = colorIdx * 4;
            var r6 = isFadeOut
                ? InterpolateChannel6(sourceRgb6[src], 0, step, clampedSteps)
                : InterpolateChannel6(0, sourceRgb6[src], step, clampedSteps);
            var g6 = isFadeOut
                ? InterpolateChannel6(sourceRgb6[src + 1], 0, step, clampedSteps)
                : InterpolateChannel6(0, sourceRgb6[src + 1], step, clampedSteps);
            var b6 = isFadeOut
                ? InterpolateChannel6(sourceRgb6[src + 2], 0, step, clampedSteps)
                : InterpolateChannel6(0, sourceRgb6[src + 2], step, clampedSteps);
            destinationRgba8[dst] = ArenaPalette.Expand6To8(r6);
            destinationRgba8[dst + 1] = ArenaPalette.Expand6To8(g6);
            destinationRgba8[dst + 2] = ArenaPalette.Expand6To8(b6);
            destinationRgba8[dst + 3] = 255;
        }
    }

    private static byte InterpolateChannel6(byte start6, byte target6, int stepIndex, int steps)
    {
        if (stepIndex <= 0)
            return start6;

        if (steps <= 1 || stepIndex >= steps)
            return target6;

        var cur = (ushort)(start6 << 8);
        var diffFixed = (short)((ushort)(target6 << 8) - cur);
        var stepDelta = (short)(diffFixed / steps);

        for (var i = 0; i < stepIndex; i++)
        {
            cur = (ushort)(cur + (ushort)stepDelta);

            if ((short)cur < 0)
                cur = 0;
        }

        return (byte)Math.Clamp(cur >> 8, 0, 63);
    }
}
