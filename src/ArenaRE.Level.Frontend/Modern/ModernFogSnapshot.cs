namespace ArenaRE;

/// <summary>Pre-tick fog state captured immediately after Classic world rendering.</summary>
public readonly record struct ModernFogSnapshot(
    bool IsFogActive,
    bool IsFogOverlayActive,
    bool IsFogOverlayApplied,
    byte StaleFogSkyMode,
    bool IsSkyFog,
    byte FogFillColor,
    ushort FogScrollX,
    ushort FogScrollY,
    bool FloorUsedNormalLight);
