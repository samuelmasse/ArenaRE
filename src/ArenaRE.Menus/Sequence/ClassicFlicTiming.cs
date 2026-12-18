namespace ArenaRE;

/// <summary>Computes PIT-quantized FLIC frame delay intervals matching classic Arena timing.</summary>
public static class ClassicFlicTiming
{
    private const int FlicTickDivisorMs = 55;

    /// <summary>Computes PIT tick count per frame for raw FLIC header speed <paramref name="speedMs"/>.</summary>
    /// <param name="speedMs">Raw FLIC header speed field in milliseconds.</param>
    public static int ComputeFrameDelayTicks(int speedMs)
    {
        if (speedMs <= 0)
            return 1;

        var clampedMs = Math.Max(FlicTickDivisorMs, speedMs);
        return Math.Max(1, clampedMs / FlicTickDivisorMs);
    }

    /// <summary>Computes FLIC frame step duration in seconds for raw FLIC header speed <paramref name="speedMs"/>.</summary>
    /// <param name="speedMs">Raw FLIC header speed field in milliseconds.</param>
    public static double ComputeFrameDelaySeconds(int speedMs)
    {
        var clampedMs = Math.Max(FlicTickDivisorMs, speedMs);
        var delayTicks = Math.Max(1, clampedMs / FlicTickDivisorMs);
        return delayTicks * WorldClock.SecondsPerPitTick;
    }
}
