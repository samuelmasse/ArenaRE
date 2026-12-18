namespace ArenaRE;

/// <summary>Tavern room rental tier option (all 5 tiers, 0..4).</summary>
/// <param name="RoomTier">0..4 room tier index.</param>
/// <param name="Name">Unpacked inn room tier display name.</param>
/// <param name="NightlyBasePrice">Pre-holiday base gold price per day.</param>
/// <param name="NightlyPrice">Holiday-scaled nightly price.</param>
/// <param name="IsFreeHoliday">Whether today's Tavern holiday grants a free 1-day room.</param>
public readonly record struct TavernRoomOption(
    int RoomTier,
    string Name,
    ushort NightlyBasePrice,
    uint NightlyPrice,
    bool IsFreeHoliday);
