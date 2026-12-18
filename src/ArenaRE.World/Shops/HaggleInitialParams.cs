namespace ArenaRE;

/// <summary>Initial calculated haggle bounds for a negotiation session.</summary>
/// <param name="RoundsLeft">Initial merchant patience counter.</param>
/// <param name="Limit">Hard minimum buy price or maximum sell price.</param>
/// <param name="MoodTerm">Signed counter-offer midpoint mood adjustment.</param>
public readonly record struct HaggleInitialParams(
    byte RoundsLeft,
    ushort Limit,
    short MoodTerm);
