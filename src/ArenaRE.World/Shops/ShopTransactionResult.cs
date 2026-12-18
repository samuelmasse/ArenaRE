namespace ArenaRE;

/// <summary>Generic shop buy or sell transaction outcome.</summary>
/// <param name="Succeeded">Whether the transaction completed.</param>
/// <param name="Reason">Failure reason when <paramref name="Succeeded"/> is false.</param>
/// <param name="GoldDelta">Signed net gold change applied to the player.</param>
/// <param name="InventorySlot">Destination or removed inventory slot index, or -1 if none.</param>
public readonly record struct ShopTransactionResult(
    bool Succeeded,
    string Reason,
    long GoldDelta,
    int InventorySlot);
