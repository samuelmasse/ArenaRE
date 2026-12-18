namespace ArenaRE;

/// <summary>Timing and quantized step counters owned by <see cref="ClassicPaletteFade"/>.</summary>
public struct ClassicPaletteFadeState
{
    /// <summary>Active fade phase mode.</summary>
    public ClassicPaletteFadeMode Mode;

    /// <summary>Total quantized steps for the active fade.</summary>
    public int TotalSteps;

    /// <summary>Current quantized brightness step.</summary>
    public int CurrentStep;

    /// <summary>VGA vertical retraces waited per quantized upload step.</summary>
    public int ActiveRetracesPerStep;

    /// <summary>Duration in seconds of each quantized step.</summary>
    public double ActiveStepDurationSeconds;

    /// <summary>Elapsed seconds in the active fade.</summary>
    public double ElapsedSeconds;

    /// <summary>Sub-frame time carried past completion of the last fade.</summary>
    public double OverflowSeconds;
}
