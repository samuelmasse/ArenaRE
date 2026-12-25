namespace ArenaRE;

/// <summary>Vertex layout for 3D Arena voxel walls, raised blocks, doors, floors, ceilings, and chasm surfaces.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct GpuWorldVertex
{
    /// <summary>Discard texel palette index 0 (fences, doors, raised blocks, transparent chasm edges).</summary>
    public const uint FlagTransparentZero = 1u << 0;
    /// <summary>Ignore lighting and render at full brightness (lava chasm, glowing faces).</summary>
    public const uint FlagFullbright = 1u << 1;
    /// <summary>Use fixed shade row packed in bits 8..15 instead of dynamic point lighting.</summary>
    public const uint FlagHasShadeOverride = 1u << 2;
    /// <summary>Apply 4x4 Bayer dissolve using threshold packed in bits 16..23 (Passwall / Create Wall).</summary>
    public const uint FlagDissolve = 1u << 3;
    /// <summary>Clamp V texel coordinate to [0..Height-1] instead of wrapping.</summary>
    public const uint FlagClampV = 1u << 4;
    /// <summary>Push vertex depth to the background plane so low indoor ceilings sit behind taller foreground walls.</summary>
    public const uint FlagBackgroundDepth = 1u << 5;
    /// <summary>Interpolate Classic per-endpoint wall shade rows (bits 8..11) linearly in screen space (bit 12 = near span).</summary>
    public const uint FlagHasClassicWallShade = 1u << 6;
    /// <summary>Scales indoor ceiling light distance by <c>(flags >> 8) / 255</c> for Classic eyeHeight=50 floor-table light.</summary>
    public const uint FlagCeilingLightUsesFloorScale = 1u << 7;
    /// <summary>Clamps out-of-range U (&lt; 0 or &gt;= width) to width-1 matching Classic near-wall overflow clamping.</summary>
    public const uint FlagClampClassicNearUOverflow = 1u << 24;

    /// <summary>World position (X = east, Y = up above floor, Z = south).</summary>
    public Vec3 WorldPos;
    /// <summary>Texel coordinates (U, V) in texture pixel space.</summary>
    public Vec2 TexCoord;
    /// <summary>Outward horizontal face normal (NX, NZ) for behind-wall lighting, or (0, 0) for horizontal planes.</summary>
    public Vec2 NormalXZ;
    /// <summary>Texture slot index in the GPU texture info table.</summary>
    public uint TexId;
    /// <summary>Packed surface flags, optional shade override (bits 8..15), and dissolve threshold (bits 16..23).</summary>
    public uint Flags;
}
