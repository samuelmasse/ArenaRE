namespace ArenaRE;

/// <summary>Texture horizontal span and vertical slicing parameters for a wall span.</summary>
/// <param name="TexUStart">Starting horizontal texel byte offset (0..4032, multiples of 64).</param>
/// <param name="TexUSpan">Horizontal texel byte span (0..4096, multiples of 64).</param>
/// <param name="FlipU">Whether horizontal texture column sampling is reversed.</param>
/// <param name="TopWallRepeats">Multi-story vertical repeat count (0 for single-story wall).</param>
/// <param name="TextureHeight">Vertical texel span (typically 64).</param>
/// <param name="TextureStartRow">Vertical texel starting row.</param>
public readonly record struct WallSpanTexture(
    int TexUStart,
    int TexUSpan,
    bool FlipU,
    int TopWallRepeats,
    int TextureHeight,
    int TextureStartRow);
