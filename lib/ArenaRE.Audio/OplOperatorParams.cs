namespace ArenaRE;

/// <summary>Single YM3812 OPL2 operator register group parsed from a Miles timbre entry.</summary>
public readonly record struct OplOperatorParams(
    byte Characteristics,
    byte Level,
    byte AttackDecay,
    byte SustainRelease,
    byte Wave);
