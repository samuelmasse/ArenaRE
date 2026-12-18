namespace ArenaRE;

/// <summary>Horizontal lighting gradient and visibility effects for a wall span.</summary>
/// <param name="StartLight88">Starting 8.8 fixed-point light level.</param>
/// <param name="LightDelta">Signed shade-row delta across the face.</param>
/// <param name="TransparentZero">Whether palette index 0 is skipped.</param>
/// <param name="DissolveFrame">Passwall or Create Wall 0..15 dissolve frame, or -1 for normal wall.</param>
public readonly record struct WallSpanLighting(
    int StartLight88,
    int LightDelta,
    bool TransparentZero,
    int DissolveFrame);
