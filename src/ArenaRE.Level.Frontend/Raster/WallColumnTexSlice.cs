namespace ArenaRE;

/// <summary>Texture column sampling slice and dissolve state for a vertical wall column.</summary>
/// <param name="TextureColumn">Texture column index (0..63).</param>
/// <param name="TextureHeight">Height in texels sampled across the column.</param>
/// <param name="TextureStartRow">Starting texel row within the column.</param>
/// <param name="TopWallRepeats">Vertical repetition count for multi-story upper columns (0 = standard column).</param>
/// <param name="DissolveFrame">Optional 16-frame dissolve index (0..15), or -1 when solid.</param>
public readonly record struct WallColumnTexSlice(
    int TextureColumn,
    int TextureHeight,
    int TextureStartRow,
    int TopWallRepeats,
    int DissolveFrame);
