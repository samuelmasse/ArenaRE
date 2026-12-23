namespace ArenaRE;

/// <summary>Snapshot of mutable fog and light-table transition state preserved across an initial world preview render.</summary>
public readonly record struct FogPreviewSnapshot(
    LevelLightFogFlagsState FogFlags,
    LevelLightRangeState Range,
    LevelLightDayCycleState DayCycle,
    LightTable? ActiveLightTable,
    VgaRgb6 ActiveLampColor,
    int NearLightCount,
    ushort SavedMapFlags,
    uint PackedCarryFlags);
