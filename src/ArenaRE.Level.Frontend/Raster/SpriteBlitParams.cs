namespace ArenaRE;

/// <summary>Complete geometry, flags, and shading parameters for scaled billboard sprite blitting.</summary>
/// <param name="Rect">Source and destination sprite rectangles.</param>
/// <param name="Flags">Mirror, fullbright, translucent, puddle, and format flags.</param>
/// <param name="Shading">Light table and translucent remap parameters.</param>
public readonly record struct SpriteBlitParams(
    SpriteBlitRect Rect,
    SpriteBlitFlags Flags,
    SpriteBlitShading Shading);
