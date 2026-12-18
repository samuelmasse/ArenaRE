namespace ArenaRE;

/// <summary>Projected screen-space endpoints of a vertical wall face span.</summary>
/// <param name="ScreenX0">Start endpoint screen X.</param>
/// <param name="TopY0">Start endpoint top screen Y.</param>
/// <param name="BotY0">Start endpoint bottom screen Y.</param>
/// <param name="ScreenX1">End endpoint screen X.</param>
/// <param name="TopY1">End endpoint top screen Y.</param>
/// <param name="BotY1">End endpoint bottom screen Y.</param>
public readonly record struct WallSpanScreen(
    short ScreenX0,
    short TopY0,
    short BotY0,
    short ScreenX1,
    short TopY1,
    short BotY1);
