namespace ArenaRE;

/// <summary>Temple HP healing outcome.</summary>
/// <param name="Succeeded">Whether the player was healed.</param>
/// <param name="AlreadyHealthy">Whether the temple refused because the player was already at full HP.</param>
/// <param name="CostPaid">Gold deducted (0 on free heal holiday or refusal).</param>
/// <param name="HpRestored">Hit points restored.</param>
/// <param name="Reason">Refusal or failure reason.</param>
public readonly record struct TempleHealResult(
    bool Succeeded,
    bool AlreadyHealthy,
    uint CostPaid,
    int HpRestored,
    string Reason);
