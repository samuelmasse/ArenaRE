namespace ArenaRE;

/// <summary>Result of rolling the main-quest city or building hint chance.</summary>
/// <param name="Roll">Rolled value in [1, 100].</param>
/// <param name="Limit">Level-scaled threshold min(byte(level + 1) * 10, 90).</param>
/// <param name="Succeeded">Whether Roll &lt;= Limit.</param>
public readonly record struct HintChanceResult(ushort Roll, ushort Limit, bool Succeeded);
