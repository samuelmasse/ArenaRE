namespace ArenaRE;

/// <summary>Equipment Store repair collection outcome.</summary>
/// <param name="ClaimedCount">Number of completed repair items returned to the player's inventory.</param>
/// <param name="PendingCount">Number of repair items still unfinished at this store.</param>
/// <param name="FailedTooHeavyOrFull">Number of finished items blocked by weight or full inventory.</param>
/// <param name="SoonestRemainingMinutes">Minutes remaining on the earliest pending job (0 if none pending).</param>
/// <param name="ClaimedItems">Items claimed during this call.</param>
public readonly record struct RepairClaimResult(
    int ClaimedCount,
    int PendingCount,
    int FailedTooHeavyOrFull,
    uint SoonestRemainingMinutes,
    IReadOnlyList<InventoryItem> ClaimedItems);
