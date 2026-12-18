namespace ArenaRE;

/// <summary>Result of projecting a distant horizon mountain, cloud, volcano, or lightning bolt.</summary>
/// <param name="ScreenX">Absolute screen X coordinate.</param>
/// <param name="HorizonY">Active horizon Y row.</param>
/// <param name="Visible">Whether rotated depth exceeded <see cref="LevelSkyConstants.SkyObjectMinDepth"/>.</param>
public readonly record struct SkyObjectProjection(ushort ScreenX, ushort HorizonY, bool Visible);
