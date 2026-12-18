namespace ArenaRE;

/// <summary>Relocated locks, triggers, targets, and rebuilt flat lights for a procedural dungeon floor.</summary>
public readonly record struct DungeonFloorAnnotations(
    List<MifLock> Locks,
    List<MifTrigger> Triggers,
    List<Vec2i> Targets,
    List<MifLight> Lights);
