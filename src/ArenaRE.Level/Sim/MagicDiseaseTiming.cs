namespace ArenaRE;

/// <summary>Rolled disease timing schedule specifying Phase A and Phase B periods and durations.</summary>
/// <param name="Period">Minutes between Phase A ticks (1440 = 1 Tamriel day).</param>
/// <param name="Duration">Total Phase A duration in minutes.</param>
/// <param name="PhaseBPeriod">Minutes per Phase B tick.</param>
/// <param name="PhaseBLeft">Phase B mode sentinel.</param>
/// <param name="IsTimed">Whether the disease runs for 3..17 days rather than indefinitely.</param>
public readonly record struct MagicDiseaseTiming(
    ushort Period,
    ushort Duration,
    ushort PhaseBPeriod,
    ushort PhaseBLeft,
    bool IsTimed);
