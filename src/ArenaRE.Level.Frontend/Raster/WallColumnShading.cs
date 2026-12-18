namespace ArenaRE;

/// <summary>Shading and transparency parameters for a vertical textured wall column.</summary>
/// <param name="ShadingMode">Pixel shading mode.</param>
/// <param name="LightTable">Active light table for shaded, dithered, or translucent columns.</param>
/// <param name="ShadeRowA">Primary shade row (0..14).</param>
/// <param name="ShadeRowB">Secondary checkerboard dither shade row (0..14).</param>
/// <param name="TransparentZero">Whether texel index 0 is skipped.</param>
public readonly record struct WallColumnShading(
    PolyShadingMode ShadingMode,
    LightTable? LightTable,
    int ShadeRowA,
    int ShadeRowB,
    bool TransparentZero);
