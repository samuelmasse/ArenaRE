namespace ArenaRE;

/// <summary>Pending area or service transition raised by stairs, exits, keepers, or *MENU doors.</summary>
public readonly record struct LevelTransitionRequest(
    LevelTransitionKind Kind,
    string InteriorMif,
    int BuildingKind,
    int BuildingIndex,
    string MusicTrack,
    bool IsBreakIn,
    ArenaShopKind ShopKind,
    Vec2i TriggerTile)
{
    /// <summary>Creates a transition request carrying only kind and trigger tile.</summary>
    public static LevelTransitionRequest Simple(LevelTransitionKind kind, Vec2i triggerTile) =>
        new(kind, string.Empty, 0, -1, string.Empty, false, ArenaShopKind.None, triggerTile);
}
