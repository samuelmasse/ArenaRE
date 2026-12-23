namespace ArenaRE;

/// <summary>Door animation, chasm adjustment, depth-buffer, and temporary dissolve parameters for a wall face.</summary>
/// <param name="Door">Door animation style, progress, and active state.</param>
/// <param name="ChasmAdjust">Whether to apply the -2 screen-Y north-south chasm bank offset.</param>
/// <param name="WriteDepth">Whether to stamp this face into the per-column pick depth buffer.</param>
/// <param name="DissolveFrame">Passwall/Create Wall 0..15 dissolve frame, or -1 when solid.</param>
/// <param name="TempShadeOverride">Optional temporary wall shade row override.</param>
/// <param name="DrawDarkWhenAborted">Whether to render solid dark fill instead of culling on dark abort.</param>
public readonly record struct WallFaceEffects(
    WallFaceDoorState Door,
    bool ChasmAdjust,
    bool WriteDepth,
    int DissolveFrame,
    int? TempShadeOverride,
    bool DrawDarkWhenAborted);
