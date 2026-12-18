namespace ArenaRE;

/// <summary>Location rest legality evaluation including tavern room tier and illegal city loitering status.</summary>
public readonly record struct RestLegalityResult(
    bool CanRest,
    bool IsTavernRoom,
    int RoomTier,
    bool IsIllegalCityRest,
    bool LoiteringGuardWarning,
    string BlockReason);
