namespace ArenaRE;

/// <summary>Pixel shading mode for classic software polygon, wall column, and horizontal span rasterization.</summary>
public enum PolyShadingMode
{
    /// <summary>Unshaded fullbright texel copy.</summary>
    Unshaded = 0,
    /// <summary>Single light-table shade row lookup.</summary>
    Shaded = 1,
    /// <summary>Checkerboard dither alternating between two adjacent shade rows.</summary>
    Dithered = 2,
    /// <summary>Translucent shading of existing framebuffer pixels through a light-table row.</summary>
    Translucent = 3,
    /// <summary>Flat solid palette index fill.</summary>
    Solid = 4,
}
