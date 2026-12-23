namespace ArenaRE;

/// <summary>Cohesive lighting, fog, and backdrop snapshot captured right after Classic world rendering.</summary>
public readonly record struct ModernLightSnapshot(
    ModernSurfaceLightSnapshot Surface,
    ModernFogSnapshot Fog,
    ModernSkyWaterSnapshot SkyWater);
