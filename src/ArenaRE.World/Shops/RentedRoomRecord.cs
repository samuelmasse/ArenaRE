namespace ArenaRE;

/// <summary>Tavern rented room record persisted per inn.</summary>
/// <param name="LocationKey">Encoded city or wilderness location identifier.</param>
/// <param name="BuildingIndex">Index into <see cref="WorldGeography.CityBuildings"/> (-1 for wilderness inns).</param>
/// <param name="RoomTier">0..4 rented room tier (Single through Emperor's Suite).</param>
/// <param name="ExpiresAtMinute">Total game clock minute when the room rental expires.</param>
public readonly record struct RentedRoomRecord(
    uint LocationKey,
    int BuildingIndex,
    int RoomTier,
    uint ExpiresAtMinute);
