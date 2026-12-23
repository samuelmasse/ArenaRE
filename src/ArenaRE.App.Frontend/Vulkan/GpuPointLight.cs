namespace ArenaRE;

/// <summary>World-space 2D point light entry uploaded to the Modern Vulkan fragment shaders.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct GpuPointLight
{
    /// <summary>Light X coordinate in Arena world units.</summary>
    public float X;
    /// <summary>Light Z coordinate in Arena world units.</summary>
    public float Z;
    /// <summary>Outer light falloff radius in Arena world units.</summary>
    public float Radius;
    /// <summary>Padding to 16-byte alignment.</summary>
    public float Pad;
}
