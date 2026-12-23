namespace ArenaRE;

/// <summary>128-byte push constants shared by <c>ArenaWorld.slang</c> and <c>ArenaSprite.slang</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct ArenaWorldPushConstants
{
    /// <summary>Column-major world-to-clip view-projection matrix.</summary>
    public Mat4 ViewProj;
    /// <summary>Camera world position (XYZ) and maximum distance fade reach (W).</summary>
    public Vec4 CamPosAndMaxDist;
    /// <summary>Lighting scalars: ambient shade row (X), behind-wall penalty (Y), dark row (Z), fog start distance (W).</summary>
    public Vec4 LightParams;
    /// <summary>
    /// Flags: active light count (X bits 0..7) + fog noise texId (X bits 8..20),
    /// fog fill palette index (Y bits 0..7) + packed fog scroll XZ (Y bits 8..19, 20..31),
    /// full-daylight flag (Z), outdoor/fog/volumetric-fog bits (W).
    /// </summary>
    public Vec4u RenderFlags;
    /// <summary>Optional combat hurt tint RGB (XYZ) and blend strength (W).</summary>
    public Vec4 HurtTint;
}
