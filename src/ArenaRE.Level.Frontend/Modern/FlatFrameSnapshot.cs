namespace ArenaRE;

/// <summary>Pre-tick static or effect flat snapshot preserving pre-shift world coordinates for Modern 3D rendering.</summary>
public readonly record struct FlatFrameSnapshot(
    Vec3i Position,
    int FlatIndex,
    int AnimFrame,
    LevelEntFlags Flags,
    int EffectOwnerSlot);
