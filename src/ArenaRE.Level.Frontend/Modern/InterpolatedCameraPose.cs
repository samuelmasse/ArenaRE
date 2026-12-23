namespace ArenaRE;

/// <summary>Smoothly interpolated world camera pose for Modern Vulkan 3D rendering.</summary>
public readonly record struct InterpolatedCameraPose(
    float CamX,
    float CamZ,
    float EyeUp,
    float HeadingRad,
    float HeadingSteps,
    float PitchRad);
