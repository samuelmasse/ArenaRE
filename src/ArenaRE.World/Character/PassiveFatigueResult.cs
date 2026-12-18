namespace ArenaRE;

/// <summary>Result of stepping passive per-minute fatigue drain.</summary>
/// <param name="FatigueDrained">Total fatigue points subtracted during this step.</param>
/// <param name="ExhaustionWarning">Whether fatigue is critically low (at or below 10% of max fatigue).</param>
/// <param name="Outcome">Exhaustion collapse or death outcome if fatigue dropped below zero.</param>
public readonly record struct PassiveFatigueResult(
    int FatigueDrained,
    bool ExhaustionWarning,
    ExhaustionOutcome Outcome);
