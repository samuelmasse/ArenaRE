namespace ArenaRE;

/// <summary>96-byte push constants for the native-resolution outdoor/indoor <c>ArenaSky.slang</c> backdrop pass.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct ArenaSkyPushConstants
{
    /// <summary>Normalized base horizon height (X), outdoor flag (Y), fog active flag (Z), lightning flash intensity (W).</summary>
    public Vec4 SkyParams;
    /// <summary>Fog fill palette index (X), dither gradient texId (Y), packed sky start/count (Z), and chasm/gradient flags (W).</summary>
    public Vec4u PaletteParams;
    /// <summary>Optional combat hurt tint RGB (XYZ) and blend strength (W).</summary>
    public Vec4 HurtTint;
    /// <summary>Chasm backdrop view params: focalX (X), cos(heading) (Y), horizon fade start rows (Z), fade end rows (W).</summary>
    public Vec4 ChasmViewParams;
    /// <summary>True 3D camera pitch params: sin(pitch) (X), cos(pitch) (Y), focalY (Z), baseFocalY (W).</summary>
    public Vec4 PitchParams;
    /// <summary>World-space chasm water/lava plane params: camX (X), camZ (Y), eye height above water (Z), sin(heading) (W).</summary>
    public Vec4 ChasmPlaneParams;
}
