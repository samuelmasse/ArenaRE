namespace ArenaRE;

/// <summary>Result of transforming a world quad to eye space and testing near visibility.</summary>
/// <param name="Visible">Whether at least one corner is at or beyond the near culling threshold.</param>
/// <param name="CombinedDiff">Bitwise OR of all four near-threshold depth differences.</param>
public readonly record struct QuadVisibilityResult(bool Visible, ushort CombinedDiff);
