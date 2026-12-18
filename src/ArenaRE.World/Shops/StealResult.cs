namespace ArenaRE;

/// <summary>Result of attempting to steal an item from an Equipment Store or Mages Guild.</summary>
/// <param name="Succeeded">Whether the steal succeeded and the stolen item was added to inventory.</param>
/// <param name="Lockpick">Underlying skill roll and guard witness outcome.</param>
/// <param name="StolenItem">Stolen item record when <paramref name="Succeeded"/> is true.</param>
/// <param name="InventorySlot">Inserted inventory slot index, or -1 on failure.</param>
/// <param name="Reason">Diagnostic failure reason when <paramref name="Succeeded"/> is false.</param>
public readonly record struct StealResult(
    bool Succeeded,
    ShopLockpickOutcome Lockpick,
    InventoryItem? StolenItem,
    int InventorySlot,
    string Reason);
