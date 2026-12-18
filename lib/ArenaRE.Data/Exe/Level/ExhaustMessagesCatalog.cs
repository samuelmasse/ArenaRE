namespace ArenaRE;

/// <summary>Fatigue exhaustion messages unpacked from the Arena executable.</summary>
public readonly record struct ExhaustMessagesCatalog(
    string Collapse,
    string Drown,
    string Fight);
