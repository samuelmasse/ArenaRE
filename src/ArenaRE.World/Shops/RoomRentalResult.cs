namespace ArenaRE;

/// <summary>Tavern room rental outcome.</summary>
/// <param name="Succeeded">Whether the room was rented and persisted.</param>
/// <param name="Reason">Failure reason when <paramref name="Succeeded"/> is false.</param>
/// <param name="Record">Persisted rented room record.</param>
/// <param name="GoldPaid">Gold deducted from the player.</param>
public readonly record struct RoomRentalResult(
    bool Succeeded,
    string Reason,
    RentedRoomRecord Record,
    uint GoldPaid);
