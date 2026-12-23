namespace ArenaRE;

/// <summary>Viewport-clipped screen rectangle and 8.8 fixed-point source coordinates for scaled sprite blitting.</summary>
public readonly record struct SpriteClippedBounds(
    int StartX,
    int StartY,
    int EndX,
    int EndY,
    int SrcXStart88,
    int SrcYStart88,
    int StepX88,
    int StepY88);
