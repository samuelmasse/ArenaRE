namespace ArenaRE;

/// <summary>Pre-tick actor pose, appearance, and identity snapshot for frame-synced Modern 3D rendering.</summary>
public readonly record struct ActorFrameSnapshot(
    EntMutIdx Ent,
    Vec3i Position,
    int Heading,
    int CreatureTypeId,
    int AnimFrame,
    LevelEntFlags Flags,
    LevelEntKind Kind,
    ushort ColorMaskOrRank);
