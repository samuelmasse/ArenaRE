namespace ArenaRE;

/// <summary>Inclusive minimum and maximum melee or ranged damage range.</summary>
/// <param name="Min">Minimum base damage.</param>
/// <param name="Max">Maximum base damage.</param>
public readonly record struct DamageRange(int Min, int Max);
