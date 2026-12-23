namespace ArenaRE;

/// <summary>Owns level-scoped GPU texel/sprite pools, palette, LightTable, and point-light SSBOs on <see cref="LevelVk"/>.</summary>
[Level]
public unsafe class LevelVulkanAssets(
    LevelVk vk,
    AppModernPipelines pipelines,
    LevelTextureBank textures,
    LevelClassicLightEngine lightEngine)
{
    /// <summary>Starting GPU texture ID for the 5 animated water chasm frames.</summary>
    public const uint WaterFrameBaseId = 128u;
    /// <summary>Starting GPU texture ID for the 5 animated lava chasm frames.</summary>
    public const uint LavaFrameBaseId = 133u;
    /// <summary>Fallback placeholder texture ID used when a texture slot is missing.</summary>
    public const uint FallbackTexId = 138u;
    /// <summary>Maximum number of point lights uploaded per frame.</summary>
    public const int MaxPointLights = 128;

    private const uint DynamicSlotStart = 139u;
    private const uint MaxTexInfos = 8192u;
    private const ulong TexelPoolBytes = 16ul * 1024ul * 1024ul;
    private const ulong LightTableBytes = 36ul * 256ul;
    private const ulong PaletteBytes = 256ul * 4ul;
    private const int Texture64Bytes = 64 * 64;
    private const int ChasmFrameWidth = 320;
    private const int ChasmFrameHeight = 100;
    private const int ChasmFrameBytes = ChasmFrameWidth * ChasmFrameHeight;

    private readonly VulkanBuffer[] lightTableBuffers = new VulkanBuffer[VulkanGraphicsSession.FramesInFlight];
    private readonly VulkanBuffer[] paletteBuffers = new VulkanBuffer[VulkanGraphicsSession.FramesInFlight];
    private readonly VulkanBuffer[] pointLightBuffers = new VulkanBuffer[VulkanGraphicsSession.FramesInFlight];
    private readonly VkDescriptorSet[] sceneSets = new VkDescriptorSet[VulkanGraphicsSession.FramesInFlight];
    private readonly Dictionary<object, uint> rawSpriteIds = [];
    private readonly Dictionary<PaletteRemapKey, uint> remapLutIds = [];
    private PoolGpuState gpu;
    private PoolMaskState masks;

    /// <summary>Gets whether the GPU descriptor sets and pools have been initialized.</summary>
    public bool IsInitialized => gpu.Initialized;

    /// <summary>Gets live GPU texel pool and texture slot utilization diagnostics.</summary>
    public VulkanAssetStats Stats => new(
        gpu.NextTexelByte, TexelPoolBytes, gpu.NextTexId, MaxTexInfos, rawSpriteIds.Count, remapLutIds.Count, gpu.PoolOverflowCount);

    /// <summary>Gets the active Set 0 scene descriptor set for frame-in-flight <paramref name="slot"/>.</summary>
    public VkDescriptorSet GetSceneDescriptorSet(int slot) => sceneSets[slot];

    /// <summary>Returns a read-only view of the point lights uploaded for frame-in-flight <paramref name="slot"/>.</summary>
    public ReadOnlySpan<GpuPointLight> GetUploadedPointLights(int slot, int count) =>
        gpu.Initialized && (uint)slot < (uint)pointLightBuffers.Length && count > 0
            ? new((void*)pointLightBuffers[slot].MappedPointer, Math.Clamp(count, 0, MaxPointLights))
            : [];

    /// <summary>Ensures GPU buffers exist and static level textures match <see cref="LevelTextureBank.LoadVersion"/>.</summary>
    public void EnsureReady()
    {
        if (!gpu.Initialized)
            InitializeBuffers();

        if (masks.LoadedVersion != textures.LoadVersion)
            UploadStaticLevelTextures();
    }

    /// <summary>Resolves a 1-based level 64x64 wall/floor/cap texture ID into a valid GPU texture ID.</summary>
    public uint ResolveWorldTexId(int textureId)
    {
        if ((uint)textureId < 128u && masks.LoadedWorldMask[textureId])
            return (uint)textureId;

        if (masks.LoadedWorldMask[1])
            return 1u;

        return FallbackTexId;
    }

    /// <summary>Resolves an animated water or lava chasm frame (0..4) into its GPU texture ID.</summary>
    public uint ResolveChasmAnimTexId(bool isLava, int frameIndex)
    {
        var idx = ((frameIndex % LevelTextureBank.ChasmAnimFrameCount) + LevelTextureBank.ChasmAnimFrameCount)
            % LevelTextureBank.ChasmAnimFrameCount;
        var id = (isLava ? LavaFrameBaseId : WaterFrameBaseId) + (uint)idx;
        return masks.LoadedChasmMask[(isLava ? 5 : 0) + idx] ? id : ResolveWorldTexId(1);
    }

    /// <summary>Gets or uploads an 8-bit indexed sprite or sky graphic into the level GPU texel pool.</summary>
    public uint GetOrUploadRawSprite(byte[] pixels, int width, int height) =>
        GetOrUploadKeyedSprite(pixels, pixels, width, height);

    /// <summary>Gets or uploads an 8-bit indexed graphic keyed by stable owner object <paramref name="key"/>.</summary>
    public uint GetOrUploadKeyedSprite(object key, ReadOnlySpan<byte> pixels, int width, int height)
    {
        if (width <= 0 || height <= 0 || pixels.Length < width * height)
            return FallbackTexId;

        if (rawSpriteIds.TryGetValue(key, out var existing))
            return existing;

        var id = AppendTexture(pixels[..(width * height)], (uint)width, (uint)height, 0u);
        return id != FallbackTexId ? (rawSpriteIds[key] = id) : id;
    }

    /// <summary>Gets or uploads a 256-byte townsfolk palette-remap LUT into the level GPU texel pool.</summary>
    public uint GetOrUploadRemapLut(ushort colorMask, int provinceIndex, ReadOnlySpan<byte> remap256)
    {
        if (remap256.Length < 256)
            return FallbackTexId;

        var key = new PaletteRemapKey(colorMask, provinceIndex);

        if (remapLutIds.TryGetValue(key, out var existing))
            return existing;

        var id = AppendTexture(remap256[..256], 256u, 1u, 0u);
        return id != FallbackTexId ? (remapLutIds[key] = id) : id;
    }

    /// <summary>Gets or uploads the 128x128 8-bit outdoor volumetric fog noise texture into the level GPU texel pool.</summary>
    public uint GetOrUploadFogNoiseTexture(ReadOnlySpan<ushort> noiseMap)
    {
        if (masks.FogNoiseTexId != 0u)
            return masks.FogNoiseTexId;

        const int dim = LevelLightConstants.FogNoiseDim;
        const int count = dim * dim;

        if (noiseMap.Length < count)
            return 0u;

        var scratch = masks.FogNoiseScratch ??= new byte[count];
        LevelVulkanAssetHelpers.NormalizeFogNoise(noiseMap, scratch, count);
        var id = AppendTexture(scratch, dim, dim, 0u);
        return masks.FogNoiseTexId = id == FallbackTexId ? 0u : id;
    }

    /// <summary>Uploads the active RGBA8 palette, LightTable, and point lights for frame slot <paramref name="slot"/>.</summary>
    public uint UploadPerFrameLighting(
        int slot,
        ReadOnlySpan<byte> paletteRgba8,
        float camX,
        float camZ,
        LightTable? lightTableOverride,
        int playerLightRadius,
        bool suppressNearLightsForFog)
    {
        paletteRgba8[..(int)PaletteBytes].CopyTo(new Span<byte>((void*)paletteBuffers[slot].MappedPointer, (int)PaletteBytes));
        var lgtDst = new Span<byte>((void*)lightTableBuffers[slot].MappedPointer, (int)LightTableBytes);
        LevelVulkanAssetHelpers.CopyLightTableBlock(lightTableOverride ?? lightEngine.ActiveLightTable, lgtDst[..4096]);
        LevelVulkanAssetHelpers.CopyLightTableBlock(lightEngine.NormalLightTable, lgtDst.Slice(4096, 4096));
        var fogGridDst = lgtDst.Slice(8192, 1024);
        var fogGridSrc = lightEngine.LastFogGridQuantized;

        if (fogGridSrc.Length >= 1000)
            fogGridSrc[..1000].CopyTo(fogGridDst);
        else fogGridDst.Clear();

        return UploadPointLights(slot, camX, camZ, playerLightRadius, suppressNearLightsForFog);
    }

    private uint UploadPointLights(int slot, float camX, float camZ, int playerLightRadius, bool suppressNearLightsForFog)
    {
        var dst = new Span<GpuPointLight>((void*)pointLightBuffers[slot].MappedPointer, MaxPointLights);
        var count = 0;

        if (playerLightRadius > 0)
            dst[count++] = new() { X = camX, Z = camZ, Radius = playerLightRadius };

        if (!suppressNearLightsForFog)
            LevelVulkanAssetHelpers.AppendLights(dst, lightEngine.NearLights, 1, MaxPointLights, ref count);

        LevelVulkanAssetHelpers.AppendLights(dst, lightEngine.DynamicLights, 0, MaxPointLights, ref count);

        if (count == 0)
            dst[0] = default;

        return (uint)count;
    }

    private void InitializeBuffers()
    {
        pipelines.EnsureLoaded();
        masks.LoadedWorldMask = new bool[128];
        masks.LoadedChasmMask = new bool[10];
        masks.LoadedVersion = -1;
        gpu.TexelBuffer = vk.CreateBuffer(TexelPoolBytes, VkBufferUsageFlags.StorageBuffer, VulkanMemoryUsage.CpuToGpu);
        gpu.TexInfoBuffer = vk.CreateBuffer(
            MaxTexInfos * (ulong)sizeof(GpuTexInfo), VkBufferUsageFlags.StorageBuffer, VulkanMemoryUsage.CpuToGpu);

        var count = (uint)sceneSets.Length;
        var poolSize = new VkDescriptorPoolSize { Type = VkDescriptorType.StorageBuffer, DescriptorCount = count * 5u };
        var poolInfo = new VkDescriptorPoolCreateInfo { MaxSets = count, PoolSizeCount = 1, PPoolSizes = &poolSize };
        gpu.DescriptorPool = vk.CreateDescriptorPool(in poolInfo);
        var setLayout = pipelines.Handles.Scene.SetLayout;
        var lightBytes = (ulong)MaxPointLights * (ulong)sizeof(GpuPointLight);

        for (var i = 0; i < sceneSets.Length; i++)
        {
            lightTableBuffers[i] = vk.CreateBuffer(LightTableBytes, VkBufferUsageFlags.StorageBuffer, VulkanMemoryUsage.CpuToGpu);
            paletteBuffers[i] = vk.CreateBuffer(PaletteBytes, VkBufferUsageFlags.StorageBuffer, VulkanMemoryUsage.CpuToGpu);
            pointLightBuffers[i] = vk.CreateBuffer(lightBytes, VkBufferUsageFlags.StorageBuffer, VulkanMemoryUsage.CpuToGpu);
            sceneSets[i] = AllocateAndWriteSet(i, setLayout);
        }

        gpu.Initialized = true;
    }

    private VkDescriptorSet AllocateAndWriteSet(int slot, VkDescriptorSetLayout setLayout)
    {
        var alloc = new VkDescriptorSetAllocateInfo
        {
            DescriptorPool = gpu.DescriptorPool, DescriptorSetCount = 1, PSetLayouts = &setLayout,
        };
        VkDescriptorSet set = default;
        vk.Vk.AllocateDescriptorSets(vk.Device, &alloc, &set).EnsureSuccess("vkAllocateDescriptorSets");

        var infos = stackalloc VkDescriptorBufferInfo[5];
        infos[0] = new() { Buffer = gpu.TexelBuffer.Buffer, Offset = 0, Range = gpu.TexelBuffer.Size };
        infos[1] = new() { Buffer = gpu.TexInfoBuffer.Buffer, Offset = 0, Range = gpu.TexInfoBuffer.Size };
        infos[2] = new() { Buffer = lightTableBuffers[slot].Buffer, Offset = 0, Range = lightTableBuffers[slot].Size };
        infos[3] = new() { Buffer = paletteBuffers[slot].Buffer, Offset = 0, Range = paletteBuffers[slot].Size };
        infos[4] = new() { Buffer = pointLightBuffers[slot].Buffer, Offset = 0, Range = pointLightBuffers[slot].Size };

        var writes = stackalloc VkWriteDescriptorSet[5];

        for (uint b = 0; b < 5; b++)
        {
            writes[b] = new()
            {
                DstSet = set, DstBinding = b, DescriptorCount = 1,
                DescriptorType = VkDescriptorType.StorageBuffer, PBufferInfo = &infos[b],
            };
        }

        vk.Vk.UpdateDescriptorSets(vk.Device, 5, writes, 0, null);
        return set;
    }

    private void UploadStaticLevelTextures()
    {
        if (masks.LoadedVersion >= 0)
            vk.Vk.DeviceWaitIdle(vk.Device);

        rawSpriteIds.Clear();
        remapLutIds.Clear();
        masks.FogNoiseTexId = 0u;
        masks.LoadedWorldMask.AsSpan().Clear();
        masks.LoadedChasmMask.AsSpan().Clear();
        gpu.NextTexelByte = 0u;
        gpu.NextTexId = DynamicSlotStart;
        gpu.PoolOverflowCount = 0;

        var infos = new Span<GpuTexInfo>((void*)gpu.TexInfoBuffer.MappedPointer, (int)MaxTexInfos);
        infos.Clear();
        var texelDst = new Span<byte>((void*)gpu.TexelBuffer.MappedPointer, (int)TexelPoolBytes);
        var fallbackOff = ReserveTexels(4u);
        texelDst[(int)fallbackOff] = 0;
        infos[(int)FallbackTexId] = new() { Offset = fallbackOff, Width = 1u, Height = 1u, Flags = 0u };

        for (var id = 1; id < 128; id++)
        {
            var tex = textures.GetTexture64(id);

            if (tex == null || tex.Length < Texture64Bytes)
                continue;

            var offset = ReserveTexels(Texture64Bytes);
            tex.AsSpan(0, Texture64Bytes).CopyTo(texelDst.Slice((int)offset, Texture64Bytes));
            infos[id] = new() { Offset = offset, Width = 64u, Height = 64u, Flags = 0u };
            masks.LoadedWorldMask[id] = true;
        }

        UploadChasmFrames(texelDst, infos, isLava: false);
        UploadChasmFrames(texelDst, infos, isLava: true);
        masks.LoadedVersion = textures.LoadVersion;
    }

    private void UploadChasmFrames(Span<byte> texelDst, Span<GpuTexInfo> infos, bool isLava)
    {
        var baseId = isLava ? LavaFrameBaseId : WaterFrameBaseId;
        var maskOff = isLava ? 5 : 0;

        for (var f = 0; f < LevelTextureBank.ChasmAnimFrameCount; f++)
        {
            var src = isLava ? textures.GetLavaBackdropFrame(f) : textures.GetWaterBackdropFrame(f);

            if (src == null || src.Length < ChasmFrameBytes)
                continue;

            var offset = ReserveTexels(ChasmFrameBytes);
            src.AsSpan(0, ChasmFrameBytes).CopyTo(texelDst.Slice((int)offset, ChasmFrameBytes));
            infos[(int)(baseId + (uint)f)] = new() { Offset = offset, Width = ChasmFrameWidth, Height = ChasmFrameHeight, Flags = 0u };
            masks.LoadedChasmMask[maskOff + f] = true;
        }
    }

    private uint AppendTexture(ReadOnlySpan<byte> pixels, uint width, uint height, uint flags)
    {
        var byteLen = (uint)pixels.Length;

        if (gpu.NextTexId >= MaxTexInfos || gpu.NextTexelByte + byteLen + 4u > TexelPoolBytes)
        {
            gpu.PoolOverflowCount++;
            return FallbackTexId;
        }

        var offset = ReserveTexels(byteLen);
        var texelDst = new Span<byte>((void*)gpu.TexelBuffer.MappedPointer, (int)TexelPoolBytes);
        pixels.CopyTo(texelDst.Slice((int)offset, (int)byteLen));

        var id = gpu.NextTexId++;
        var infos = new Span<GpuTexInfo>((void*)gpu.TexInfoBuffer.MappedPointer, (int)MaxTexInfos);
        infos[(int)id] = new() { Offset = offset, Width = width, Height = height, Flags = flags };
        return id;
    }

    private uint ReserveTexels(uint byteLen)
    {
        var offset = gpu.NextTexelByte;
        gpu.NextTexelByte += (byteLen + 3u) & ~3u;
        return offset;
    }

    private struct PoolGpuState
    {
        public VulkanBuffer TexelBuffer;
        public VulkanBuffer TexInfoBuffer;
        public VkDescriptorPool DescriptorPool;
        public uint NextTexelByte;
        public uint NextTexId;
        public int PoolOverflowCount;
        public bool Initialized;
    }

    private struct PoolMaskState
    {
        public bool[] LoadedWorldMask;
        public bool[] LoadedChasmMask;
        public byte[]? FogNoiseScratch;
        public uint FogNoiseTexId;
        public int LoadedVersion;
    }
}
