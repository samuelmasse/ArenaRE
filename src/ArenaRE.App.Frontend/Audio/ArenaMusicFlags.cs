namespace ArenaRE;

/// <summary>Gameplay state flags supplied to <see cref="ArenaMusicContext"/>.</summary>
public readonly record struct ArenaMusicFlags(
    bool IsInCombat,
    bool IsSwimming,
    bool IsBrokenIn,
    bool IsNight,
    bool IsDesertClimate,
    bool IsCityArrival,
    bool IsFmBackend);
