namespace ArenaRE;

/// <summary>Door animation, chasm adjustment, depth-buffer, and temporary dissolve parameters for a wall face.</summary>
/// <param name="IsDoor">Whether the face represents a door.</param>
/// <param name="DoorStyle">Door animation style (0 swing, 1 slide, 2 raise, 3 split).</param>
/// <param name="DoorProgress">Door open progress step (0..8).</param>
/// <param name="ChasmAdjust">Whether to apply the -2 screen-Y north-south chasm bank offset.</param>
/// <param name="WriteDepth">Whether to stamp this face into the per-column pick depth buffer.</param>
/// <param name="DissolveFrame">Passwall/Create Wall 0..15 dissolve frame, or -1 when solid.</param>
/// <param name="TempShadeOverride">Optional temporary wall shade row override.</param>
/// <param name="DrawDarkWhenAborted">Whether to render solid dark fill instead of culling on dark abort.</param>
/// <param name="IsActiveDoor">Whether the door is actively animating on this frame, including the final closing tick.</param>
public readonly record struct WallFaceEffects(
    bool IsDoor,
    int DoorStyle,
    int DoorProgress,
    bool ChasmAdjust,
    bool WriteDepth,
    int DissolveFrame,
    int? TempShadeOverride,
    bool DrawDarkWhenAborted,
    bool IsActiveDoor);
