namespace ArenaRE;

/// <summary>Tavern room sneak-in attempt outcome.</summary>
/// <param name="Succeeded">Whether the player successfully snuck into a free 1-day room.</param>
/// <param name="Lockpick">Underlying skill roll and guard witness outcome.</param>
/// <param name="Record">Persisted 1-day room record when <paramref name="Succeeded"/> is true.</param>
/// <param name="RoomTier">Rolled 0..4 room tier when <paramref name="Succeeded"/> is true, or -1 on failure.</param>
public readonly record struct RoomSneakResult(
    bool Succeeded,
    ShopLockpickOutcome Lockpick,
    RentedRoomRecord? Record,
    int RoomTier);
