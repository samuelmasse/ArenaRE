namespace ArenaRE;

/// <summary>Key identifying a 256-byte townsfolk palette-remap LUT uploaded to the level GPU texel pool.</summary>
public readonly record struct PaletteRemapKey(ushort ColorMask, int ProvinceIndex);

/// <summary>Descriptor metadata for one packed 8-bit indexed texture or sprite frame in the GPU texel pool.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct GpuTexInfo
{
    /// <summary>Byte offset of the first texel in the packed 8-bit texel storage buffer.</summary>
    public uint Offset;

    /// <summary>Texture width in texels.</summary>
    public uint Width;

    /// <summary>Texture height in texels.</summary>
    public uint Height;

    /// <summary>Layout flags (bit 0 = column-major).</summary>
    public uint Flags;
}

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

/// <summary>48-byte push constants for the transparent HUD, first-person weapon, modal, and cursor overlay pass.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct ArenaOverlayPushConstants
{
    /// <summary>Centered 4:3 destination rectangle in normalized swapchain UVs (left, top, right, bottom).</summary>
    public Vec4 DestRect;

    /// <summary>Overlay source resolution in pixels (320x200).</summary>
    public Vec2u OverlaySize;

    /// <summary>Normalized Y coordinate where the opaque bottom HUD panel begins (147 / 200).</summary>
    public float HudTopFrac;

    /// <summary>Bit 0 = render styled widescreen side wings; bit 1 = extend boat prow edges across widescreen margins.</summary>
    public uint Flags;

    /// <summary>Widescreen HUD wing base stone RGB (XYZ) and trim brightness (W).</summary>
    public Vec4 WingTint;
}

/// <summary>Mapped window pointer coordinates for Modern Renderer + Classic UI widescreen gameplay.</summary>
public readonly record struct ModernClassicPointer(
    Vec2i ClassicPos,
    Vec2i ViewportPos,
    Vec2 WindowUv,
    float ViewportClassicWidth,
    bool IsWidescreen);

/// <summary>Compiled Vulkan layouts and pipelines owned by <see cref="AppModernPipelines"/>.</summary>
public readonly record struct AppModernPipelineHandles(
    VkDescriptorSetLayout SceneSetLayout,
    VkPipelineLayout ScenePipelineLayout,
    VkPipelineLayout SkyPipelineLayout,
    VkPipeline SkyPipeline,
    VkPipeline WorldOpaquePipeline,
    VkPipeline WorldMaskedPipeline,
    VkPipeline SpriteOpaquePipeline,
    VkPipeline SpriteTranslucentPipeline,
    VkPipeline SpriteSkyPipeline,
    VkDescriptorSetLayout OverlaySetLayout,
    VkPipelineLayout OverlayPipelineLayout,
    VkPipeline OverlayPipeline);

/// <summary>Live GPU texel-pool and texture-slot utilization snapshot for diagnostics and HUD overlays.</summary>
public readonly record struct VulkanAssetStats(
    uint TexelBytesUsed,
    ulong TexelPoolCapacity,
    uint TexSlotsUsed,
    uint TexSlotCapacity,
    int RawSpriteCount,
    int RemapLutCount,
    int PoolOverflowCount);
