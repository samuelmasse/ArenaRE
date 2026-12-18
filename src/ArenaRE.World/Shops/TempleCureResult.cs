namespace ArenaRE;

/// <summary>Temple affliction cure outcome.</summary>
/// <param name="Succeeded">Whether one or more afflictions were cured.</param>
/// <param name="AlreadyHealthy">Whether the player had no active matching afflictions.</param>
/// <param name="CostPaid">Gold deducted.</param>
/// <param name="ClearedFlags">Bitmask of cleared status flags.</param>
/// <param name="Reason">Refusal or failure reason.</param>
public readonly record struct TempleCureResult(
    bool Succeeded,
    bool AlreadyHealthy,
    uint CostPaid,
    ushort ClearedFlags,
    string Reason);
