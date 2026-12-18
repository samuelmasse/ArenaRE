namespace ArenaRE;

/// <summary>Push constants driving <c>ArenaPresent.slang</c> aspect framing and palette lookup.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct ArenaPresentPushConstants
{
    /// <summary>Normalized destination rectangle (minX, minY, maxX, maxY) inside the swapchain image.</summary>
    public Vec4 DestRect;
    /// <summary>Indexed framebuffer dimensions in pixels.</summary>
    public Vec2u FramebufferSize;
    /// <summary>Reserved alignment padding.</summary>
    public uint Pad0;
    /// <summary>Reserved alignment padding.</summary>
    public uint Pad1;
}
