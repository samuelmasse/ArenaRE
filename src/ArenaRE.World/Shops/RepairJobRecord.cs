namespace ArenaRE;

/// <summary>Equipment store repair job record (max 5 concurrent jobs).</summary>
/// <param name="LocationKey">Encoded city or location identifier where the store is located.</param>
/// <param name="BuildingIndex">Index into <see cref="WorldGeography.CityBuildings"/> for the blacksmith or store.</param>
/// <param name="Item">Item currently undergoing repair.</param>
/// <param name="ReadyAtMinute">Total game clock minute when the repair completes.</param>
/// <param name="CostGold">Gold paid for this repair job.</param>
public readonly record struct RepairJobRecord(
    uint LocationKey,
    int BuildingIndex,
    InventoryItem Item,
    uint ReadyAtMinute,
    uint CostGold);
