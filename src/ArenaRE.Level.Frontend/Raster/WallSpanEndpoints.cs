namespace ArenaRE;

/// <summary>Projected screen, camera, texture, and lighting endpoints for a wall span.</summary>
/// <param name="Screen">Screen-space column and vertical bounds.</param>
/// <param name="Camera">Camera-space horizontal endpoints and relative elevations.</param>
/// <param name="Texture">Texture horizontal span and vertical slice parameters.</param>
/// <param name="Lighting">Horizontal lighting gradient and dissolve state.</param>
public readonly record struct WallSpanEndpoints(
    WallSpanScreen Screen,
    WallSpanCamera Camera,
    WallSpanTexture Texture,
    WallSpanLighting Lighting);
