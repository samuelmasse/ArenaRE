namespace ArenaRE;

/// <summary>Camera-space coordinates and source dimensions for projecting a billboard sprite.</summary>
/// <param name="CamX">Camera-space horizontal offset.</param>
/// <param name="CamZ">Camera-space depth.</param>
/// <param name="WorldBaseY">Sprite base elevation relative to eye height.</param>
/// <param name="SrcWidth">Source sprite width in pixels.</param>
/// <param name="SrcHeight">Source sprite height in pixels.</param>
public readonly record struct SpriteProjectionInput(
    int CamX,
    int CamZ,
    int WorldBaseY,
    int SrcWidth,
    int SrcHeight);
