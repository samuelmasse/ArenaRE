namespace ArenaRE;

/// <summary>Mages Guild Detect Magic identify outcome.</summary>
/// <param name="Succeeded">Whether the item was identified.</param>
/// <param name="AlreadyIdentified">Whether the target item was already identified.</param>
/// <param name="FeePaid">Gold deducted (0 on free identify holiday or failure).</param>
/// <param name="MergedIntoSlot">Existing identified potion stack slot merged into, or -1 if left in place.</param>
/// <param name="Reason">Failure reason when <paramref name="Succeeded"/> is false.</param>
public readonly record struct IdentifyResult(
    bool Succeeded,
    bool AlreadyIdentified,
    uint FeePaid,
    int MergedIntoSlot,
    string Reason);
