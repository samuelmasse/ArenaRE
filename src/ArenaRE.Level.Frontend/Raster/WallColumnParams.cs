namespace ArenaRE;

/// <summary>Parameters for rasterizing a single vertical textured wall column.</summary>
/// <param name="ScreenX">Target screen column X (0..319).</param>
/// <param name="TopY">Unclipped top Y of the column.</param>
/// <param name="BottomY">Unclipped exclusive bottom Y of the column.</param>
/// <param name="Texture">Texture slice and dissolve parameters.</param>
/// <param name="Shading">Lighting and transparency parameters.</param>
public readonly record struct WallColumnParams(
    int ScreenX,
    int TopY,
    int BottomY,
    WallColumnTexSlice Texture,
    WallColumnShading Shading);
