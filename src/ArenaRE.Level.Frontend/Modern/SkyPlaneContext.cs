namespace ArenaRE;

/// <summary>Shared camera-space projection parameters for Modern Vulkan sky quads and 3D celestial bodies.</summary>
public readonly record struct SkyPlaneContext(
    Vec3 CamPos,
    Vec2 CamRight,
    Vec2 CamFwd,
    Vec3 CamUp3,
    Vec3 CamFwd3,
    Vec2 VisPxRange);
