namespace ArenaRE;

/// <summary>Projected screen-space origin and scaled dimensions of a billboard sprite.</summary>
/// <param name="ScreenX">Destination top-left screen X.</param>
/// <param name="ScreenY">Destination top-left screen Y.</param>
/// <param name="DstWidth">Unclipped destination width in pixels.</param>
/// <param name="DstHeight">Unclipped destination height in pixels.</param>
public readonly record struct ProjectedSpriteRect(int ScreenX, int ScreenY, int DstWidth, int DstHeight);
