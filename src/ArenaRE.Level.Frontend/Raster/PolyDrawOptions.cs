namespace ArenaRE;

/// <summary>Shading, transparency, and UV configuration for convex polygon fills.</summary>
/// <param name="ShadingMode">Active pixel shading mode.</param>
/// <param name="LightTable">Optional light table for shaded, dithered, or translucent modes.</param>
/// <param name="ShadeRowA">Primary shade row (0..14).</param>
/// <param name="ShadeRowB">Secondary checkerboard dither shade row (0..14).</param>
/// <param name="TransparentZero">Whether texel index 0 is skipped.</param>
/// <param name="SolidColor">Palette index used for solid fills.</param>
/// <param name="TextureVRowMask">Bitmask extracting row offset from 10.6 fixed-point V.</param>
public readonly record struct PolyDrawOptions(
    PolyShadingMode ShadingMode,
    LightTable? LightTable,
    int ShadeRowA,
    int ShadeRowB,
    bool TransparentZero,
    byte SolidColor,
    ushort TextureVRowMask)
{
    /// <summary>Default unshaded fullbright textured polygon draw options.</summary>
    public static PolyDrawOptions Unshaded => new(
        PolyShadingMode.Unshaded,
        null,
        0,
        0,
        false,
        0,
        LevelRasterConstants.DefaultTextureVRowMask);
}
