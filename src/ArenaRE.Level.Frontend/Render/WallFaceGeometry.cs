namespace ArenaRE;

/// <summary>Vertical world bounds, texture slicing, and cutout flags for a vertical wall face.</summary>
/// <param name="TopY">Face top world elevation (negative upward).</param>
/// <param name="BotY">Face bottom world elevation.</param>
/// <param name="TexHeight">Vertical texel span sampled across the wall.</param>
/// <param name="TexStartRow">Starting texel row within the column.</param>
/// <param name="TopWallRepeats">Multi-story upper tier repeat count (0 for standard wall).</param>
/// <param name="TransparentZero">Whether texel index 0 is skipped.</param>
/// <param name="IsDiagonal">Whether this face is a diagonal half-tile wall.</param>
public readonly record struct WallFaceGeometry(
    short TopY,
    short BotY,
    int TexHeight,
    int TexStartRow,
    int TopWallRepeats,
    bool TransparentZero,
    bool IsDiagonal);
