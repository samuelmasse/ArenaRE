namespace ArenaRE;

/// <summary>Result of a shop lockpicking or stealing roll and guard witness check.</summary>
/// <param name="Succeeded">Whether the skill roll succeeded.</param>
/// <param name="Chance">Clamped 0..100 success percentage.</param>
/// <param name="Roll">Rolled 0..99 percentile value.</param>
/// <param name="GuardsAlerted">Whether a failed attempt was witnessed and alerted town guards.</param>
public readonly record struct ShopLockpickOutcome(
    bool Succeeded,
    int Chance,
    int Roll,
    bool GuardsAlerted);
