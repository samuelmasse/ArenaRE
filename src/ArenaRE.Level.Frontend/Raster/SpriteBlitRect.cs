namespace ArenaRE;

/// <summary>Source and destination rectangle dimensions for scaled billboard sprite blitting.</summary>
/// <param name="ScreenX">Destination top-left screen X.</param>
/// <param name="ScreenY">Destination top-left screen Y.</param>
/// <param name="DstWidth">Unclipped destination width in pixels.</param>
/// <param name="DstHeight">Unclipped destination height in pixels.</param>
/// <param name="SrcWidth">Source sprite width in pixels.</param>
/// <param name="SrcHeight">Source sprite height in pixels.</param>
public readonly record struct SpriteBlitRect(
    int ScreenX,
    int ScreenY,
    int DstWidth,
    int DstHeight,
    int SrcWidth,
    int SrcHeight);
