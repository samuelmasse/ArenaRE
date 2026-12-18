namespace ArenaRE;

/// <summary>Light-table shading and translucent remap overrides for scaled billboard sprites.</summary>
/// <param name="ShadeRow">Shade row (0..14) applied when shaded.</param>
/// <param name="LightTable">Optional light table for shaded or translucent blitting.</param>
/// <param name="TranslucentRemapPrimary">Optional primary remap color replacing translucent row 14.</param>
/// <param name="TranslucentRemapSecondary">Optional secondary remap color replacing translucent row 15.</param>
/// <param name="TranslucentRow15OddByte">Optional odd-index translucent row-15 fallback byte.</param>
public readonly record struct SpriteBlitShading(
    int ShadeRow,
    LightTable? LightTable,
    byte TranslucentRemapPrimary,
    byte TranslucentRemapSecondary,
    byte TranslucentRow15OddByte);
