namespace ArenaRE;

/// <summary>Single composited sprite layer emitted for a humanoid actor.</summary>
public readonly record struct LevelOutfitLayerDraw(LevelSpriteFrame Frame, int HeightOffset, int LateralShift, bool FlipX);
