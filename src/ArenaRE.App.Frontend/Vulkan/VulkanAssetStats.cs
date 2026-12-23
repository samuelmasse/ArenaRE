namespace ArenaRE;

/// <summary>Live GPU texel-pool and texture-slot utilization snapshot for diagnostics and HUD overlays.</summary>
public readonly record struct VulkanAssetStats(
    uint TexelBytesUsed,
    ulong TexelPoolCapacity,
    uint TexSlotsUsed,
    uint TexSlotCapacity,
    int RawSpriteCount,
    int RemapLutCount,
    int PoolOverflowCount);
