namespace ArenaRE;

/// <summary>Vertex layout for 3D camera-facing billboard sprites, outdoor sky objects, and weather particles.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct GpuSpriteVertex
{
    /// <summary>Ignore lighting and render at full brightness.</summary>
    public const uint FlagFullbright = 1u << 0;
    /// <summary>Render with ghostly alpha translucency (wraiths, ghosts, invisible enemies, translucent flats).</summary>
    public const uint FlagTranslucent = 1u << 1;
    /// <summary>Use explicit shade row packed in bits 8..15 instead of dynamic point lighting.</summary>
    public const uint FlagHasShadeOverride = 1u << 2;
    /// <summary>Skip distance fog fade (distant sky celestials, mountains, clouds, precipitation).</summary>
    public const uint FlagNoFogFade = 1u << 3;
    /// <summary>Solid color mode: sample palette index packed in bits 16..23 instead of reading a texture.</summary>
    public const uint FlagSolidColor = 1u << 4;
    /// <summary>Remap non-zero sprite texels through the 256x1 LUT texture slot packed in bits 16..28.</summary>
    public const uint FlagRemapLut = 1u << 5;

    /// <summary>World position of the billboard vertex (X = east, Y = up, Z = south).</summary>
    public Vec3 WorldPos;
    /// <summary>Texel coordinates (U, V) in sprite pixel space.</summary>
    public Vec2 TexCoord;
    /// <summary>World-space horizontal center (X, Z) used for consistent per-sprite point-light sampling.</summary>
    public Vec2 WorldCenterXZ;
    /// <summary>Sprite texture slot index in the GPU texture info table.</summary>
    public uint TexId;
    /// <summary>Packed sprite flags, optional shade row (bits 8..15), and optional solid palette index (bits 16..23).</summary>
    public uint Flags;
}
