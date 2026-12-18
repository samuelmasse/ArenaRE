namespace ArenaRE;

/// <summary>Precomputed timing and magnitude parameters for starting a timed or damage-over-time spell effect.</summary>
/// <param name="Amount">Signed 16-bit magnitude encoded as an unsigned word.</param>
/// <param name="PeriodA">Minutes between Phase A ticks.</param>
/// <param name="DurationA">Total Phase A duration in minutes.</param>
/// <param name="PeriodB">Minutes between Phase B ticks.</param>
/// <param name="LeftB">Phase B mode sentinel or remaining tick count.</param>
public readonly record struct MagicEffectStartParams(
    ushort Amount,
    ushort PeriodA,
    ushort DurationA,
    ushort PeriodB,
    ushort LeftB);
