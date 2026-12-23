namespace ArenaRE;

/// <summary>Pre-tick loot pile snapshot preserving pre-physics world coordinates for Modern 3D rendering.</summary>
public readonly record struct LootFrameSnapshot(Vec3i Position, int FlatIndex);
