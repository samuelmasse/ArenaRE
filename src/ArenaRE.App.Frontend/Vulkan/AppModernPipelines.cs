namespace ArenaRE;

/// <summary>Compiles and owns app-scoped Vulkan 1.3 pipelines for Modern 3D world, sprite, sky, and HUD overlay rendering.</summary>
[App]
public unsafe class AppModernPipelines(VulkanFrameContext frameContext, AppVk vk)
{
    private const string SkyShaderResource = "Shaders/ArenaSky.spv";
    private const string WorldShaderResource = "Shaders/ArenaWorld.spv";
    private const string SpriteShaderResource = "Shaders/ArenaSprite.spv";
    private const string OverlayShaderResource = "Shaders/ArenaOverlay.spv";

    private AppModernPipelineHandles handles;
    private bool loaded;

    /// <summary>Gets whether the Modern Vulkan pipelines have been created.</summary>
    public bool IsLoaded => loaded;

    /// <summary>Gets the compiled descriptor layouts, pipeline layouts, and graphics pipelines.</summary>
    public ref readonly AppModernPipelineHandles Handles => ref handles;

    /// <summary>Compiles all embedded SPIR-V shaders and creates graphics pipelines on <see cref="AppVk"/> once.</summary>
    public void EnsureLoaded()
    {
        if (loaded || frameContext == null || vk == null)
            return;

        var colorFmt = frameContext.ColorFormat;
        var depthFmt = frameContext.DepthFormat;
        var (sceneSetLayout, overlaySetLayout, sceneLayout, skyLayout, overlayLayout) = CreateLayouts();
        handles = CreatePipelines(sceneSetLayout, overlaySetLayout, sceneLayout, skyLayout, overlayLayout, colorFmt, depthFmt);
        loaded = true;
    }

    private (
        VkDescriptorSetLayout SceneSetLayout,
        VkDescriptorSetLayout OverlaySetLayout,
        VkPipelineLayout SceneLayout,
        VkPipelineLayout SkyLayout,
        VkPipelineLayout OverlayLayout) CreateLayouts()
    {
        var sceneSetLayout = CreateSceneSetLayout();
        var overlaySetLayout = CreateOverlaySetLayout();
        var sceneLayout = CreatePipelineLayout(
            sceneSetLayout,
            (uint)sizeof(ArenaWorldPushConstants),
            VkShaderStageFlags.Vertex | VkShaderStageFlags.Fragment);
        var skyLayout = CreatePipelineLayout(
            sceneSetLayout, (uint)sizeof(ArenaSkyPushConstants), VkShaderStageFlags.Fragment);
        var overlayLayout = CreatePipelineLayout(
            overlaySetLayout, (uint)sizeof(ArenaOverlayPushConstants), VkShaderStageFlags.Fragment);
        return (sceneSetLayout, overlaySetLayout, sceneLayout, skyLayout, overlayLayout);
    }

    private AppModernPipelineHandles CreatePipelines(
        VkDescriptorSetLayout sceneSetLayout,
        VkDescriptorSetLayout overlaySetLayout,
        VkPipelineLayout sceneLayout,
        VkPipelineLayout skyLayout,
        VkPipelineLayout overlayLayout,
        VkFormat colorFmt,
        VkFormat depthFmt)
    {
        var skyMod = vk.CreateShaderModule(LoadSpirV(SkyShaderResource));
        var worldMod = vk.CreateShaderModule(LoadSpirV(WorldShaderResource));
        var spriteMod = vk.CreateShaderModule(LoadSpirV(SpriteShaderResource));
        var overlayMod = vk.CreateShaderModule(LoadSpirV(OverlayShaderResource));

        var skyPipe = BuildFullscreenPipeline(skyMod, skyLayout, colorFmt, depthFmt, alphaBlend: false);
        var worldOpaque = BuildWorldPipeline(worldMod, sceneLayout, colorFmt, depthFmt);
        var worldMasked = BuildWorldPipeline(worldMod, sceneLayout, colorFmt, depthFmt);
        var spriteOpaque = BuildSpritePipeline(
            spriteMod, sceneLayout, colorFmt, depthFmt, depthTest: true, depthWrite: true, alphaBlend: false);
        var spriteTrans = BuildSpritePipeline(
            spriteMod, sceneLayout, colorFmt, depthFmt, depthTest: true, depthWrite: false, alphaBlend: true);
        var spriteSky = BuildSpritePipeline(
            spriteMod, sceneLayout, colorFmt, depthFmt, depthTest: false, depthWrite: false, alphaBlend: true);
        var overlayPipe = BuildFullscreenPipeline(overlayMod, overlayLayout, colorFmt, VkFormat.Undefined, alphaBlend: true);

        vk.Retire(skyMod);
        vk.Retire(worldMod);
        vk.Retire(spriteMod);
        vk.Retire(overlayMod);

        var scene = new AppModernSceneHandles(sceneSetLayout, sceneLayout, skyLayout, skyPipe, worldOpaque, worldMasked);
        var sprite = new AppModernSpriteHandles(spriteOpaque, spriteTrans, spriteSky);
        var overlay = new AppModernOverlayHandles(overlaySetLayout, overlayLayout, overlayPipe);
        return new(scene, sprite, overlay);
    }

    private VkDescriptorSetLayout CreateSceneSetLayout()
    {
        var bindings = stackalloc VkDescriptorSetLayoutBinding[5];
        var stages = VkShaderStageFlags.Vertex | VkShaderStageFlags.Fragment;

        for (uint i = 0; i < 5; i++)
        {
            bindings[i] = new()
            {
                Binding = i,
                DescriptorType = VkDescriptorType.StorageBuffer,
                DescriptorCount = 1,
                StageFlags = stages,
            };
        }

        var info = new VkDescriptorSetLayoutCreateInfo { BindingCount = 5, PBindings = bindings };
        return vk.CreateDescriptorSetLayout(in info);
    }

    private VkDescriptorSetLayout CreateOverlaySetLayout()
    {
        var binding = new VkDescriptorSetLayoutBinding
        {
            Binding = 0,
            DescriptorType = VkDescriptorType.SampledImage,
            DescriptorCount = 1,
            StageFlags = VkShaderStageFlags.Fragment,
        };
        var info = new VkDescriptorSetLayoutCreateInfo { BindingCount = 1, PBindings = &binding };
        return vk.CreateDescriptorSetLayout(in info);
    }

    private VkPipelineLayout CreatePipelineLayout(VkDescriptorSetLayout setLayout, uint pushBytes, VkShaderStageFlags pushStages)
    {
        var push = new VkPushConstantRange { StageFlags = pushStages, Offset = 0, Size = pushBytes };
        var info = new VkPipelineLayoutCreateInfo
        {
            SetLayoutCount = 1,
            PSetLayouts = &setLayout,
            PushConstantRangeCount = 1,
            PPushConstantRanges = &push,
        };
        return vk.CreatePipelineLayout(in info);
    }

    private VkPipeline BuildFullscreenPipeline(
        VkShaderModule module,
        VkPipelineLayout layout,
        VkFormat colorFmt,
        VkFormat depthFmt,
        bool alphaBlend)
    {
        var vertexInput = new VkPipelineVertexInputStateCreateInfo();
        return CreatePipelineCore(module, layout, in vertexInput, colorFmt, depthFmt, depthTest: false, depthWrite: false, alphaBlend);
    }

    private VkPipeline BuildWorldPipeline(VkShaderModule module, VkPipelineLayout layout, VkFormat colorFmt, VkFormat depthFmt) =>
        BuildAttributedPipeline(
            module, layout, (uint)sizeof(GpuWorldVertex), colorFmt, depthFmt, depthTest: true, depthWrite: true, alphaBlend: false);

    private VkPipeline BuildSpritePipeline(
        VkShaderModule module,
        VkPipelineLayout layout,
        VkFormat colorFmt,
        VkFormat depthFmt,
        bool depthTest,
        bool depthWrite,
        bool alphaBlend) =>
        BuildAttributedPipeline(module, layout, (uint)sizeof(GpuSpriteVertex), colorFmt, depthFmt, depthTest, depthWrite, alphaBlend);

    private VkPipeline BuildAttributedPipeline(
        VkShaderModule module,
        VkPipelineLayout layout,
        uint stride,
        VkFormat colorFmt,
        VkFormat depthFmt,
        bool depthTest,
        bool depthWrite,
        bool alphaBlend)
    {
        var binding = new VkVertexInputBindingDescription { Binding = 0, Stride = stride, InputRate = VkVertexInputRate.Vertex };
        var attrs = stackalloc VkVertexInputAttributeDescription[5];
        attrs[0] = new() { Location = 0, Binding = 0, Format = VkFormat.R32g32b32Sfloat, Offset = 0 };
        attrs[1] = new() { Location = 1, Binding = 0, Format = VkFormat.R32g32Sfloat, Offset = 12 };
        attrs[2] = new() { Location = 2, Binding = 0, Format = VkFormat.R32g32Sfloat, Offset = 20 };
        attrs[3] = new() { Location = 3, Binding = 0, Format = VkFormat.R32Uint, Offset = 28 };
        attrs[4] = new() { Location = 4, Binding = 0, Format = VkFormat.R32Uint, Offset = 32 };
        var vertexInput = new VkPipelineVertexInputStateCreateInfo
        {
            VertexBindingDescriptionCount = 1,
            PVertexBindingDescriptions = &binding,
            VertexAttributeDescriptionCount = 5,
            PVertexAttributeDescriptions = attrs,
        };
        return CreatePipelineCore(module, layout, in vertexInput, colorFmt, depthFmt, depthTest, depthWrite, alphaBlend);
    }

    private VkPipeline CreatePipelineCore(
        VkShaderModule module,
        VkPipelineLayout layout,
        in VkPipelineVertexInputStateCreateInfo vertexInput,
        VkFormat colorFmt,
        VkFormat depthFmt,
        bool depthTest,
        bool depthWrite,
        bool alphaBlend)
    {
        ReadOnlySpan<byte> vEntry = "vertexMain\0"u8;
        ReadOnlySpan<byte> fEntry = "fragmentMain\0"u8;

        fixed (byte* pV = vEntry)
        fixed (byte* pF = fEntry)
        fixed (VkPipelineVertexInputStateCreateInfo* pVin = &vertexInput)
        {
            var stages = stackalloc VkPipelineShaderStageCreateInfo[2];
            stages[0] = new() { Stage = VkShaderStageFlags.Vertex, Module = module, PName = pV };
            stages[1] = new() { Stage = VkShaderStageFlags.Fragment, Module = module, PName = pF };
            var assembly = new VkPipelineInputAssemblyStateCreateInfo { Topology = VkPrimitiveTopology.TriangleList };
            var viewport = new VkPipelineViewportStateCreateInfo { ViewportCount = 1, ScissorCount = 1 };
            var raster = BuildRasterizationState();
            var ms = new VkPipelineMultisampleStateCreateInfo { RasterizationSamples = VkSampleCountFlags.Vk1 };
            var depth = BuildDepthState(depthTest, depthWrite);
            var blendAttach = BuildColorBlendAttachment(alphaBlend);
            var blend = new VkPipelineColorBlendStateCreateInfo { AttachmentCount = 1, PAttachments = &blendAttach };
            var dyn = stackalloc VkDynamicState[2];
            dyn[0] = VkDynamicState.Viewport;
            dyn[1] = VkDynamicState.Scissor;
            var dynState = new VkPipelineDynamicStateCreateInfo { DynamicStateCount = 2, PDynamicStates = dyn };
            var rendering = new VkPipelineRenderingCreateInfo
            {
                ColorAttachmentCount = 1, PColorAttachmentFormats = &colorFmt, DepthAttachmentFormat = depthFmt,
            };
            var info = new VkGraphicsPipelineCreateInfo
            {
                PNext = &rendering, StageCount = 2, PStages = stages, PVertexInputState = pVin,
                PInputAssemblyState = &assembly, PViewportState = &viewport, PRasterizationState = &raster,
                PMultisampleState = &ms, PDepthStencilState = &depth, PColorBlendState = &blend,
                PDynamicState = &dynState, Layout = layout,
            };
            return vk.CreateGraphicsPipeline(in info);
        }
    }

    private static VkPipelineRasterizationStateCreateInfo BuildRasterizationState() => new()
    {
        PolygonMode = VkPolygonMode.Fill,
        CullMode = VkCullModeFlags.None,
        LineWidth = 1f,
    };

    private static VkPipelineDepthStencilStateCreateInfo BuildDepthState(bool depthTest, bool depthWrite) => new()
    {
        DepthTestEnable = depthTest,
        DepthWriteEnable = depthWrite,
        DepthCompareOp = VkCompareOp.LessOrEqual,
    };

    private static VkPipelineColorBlendAttachmentState BuildColorBlendAttachment(bool alphaBlend) => new()
    {
        BlendEnable = alphaBlend,
        SrcColorBlendFactor = VkBlendFactor.SrcAlpha,
        DstColorBlendFactor = VkBlendFactor.OneMinusSrcAlpha,
        ColorBlendOp = VkBlendOp.Add,
        SrcAlphaBlendFactor = VkBlendFactor.One,
        DstAlphaBlendFactor = VkBlendFactor.OneMinusSrcAlpha,
        AlphaBlendOp = VkBlendOp.Add,
        ColorWriteMask = VkColorComponentFlags.R | VkColorComponentFlags.G | VkColorComponentFlags.B | VkColorComponentFlags.A,
    };

    private static byte[] LoadSpirV(string resourceName)
    {
        using var stream = typeof(AppModernPipelines).Assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Missing embedded SPIR-V shader '{resourceName}'.");
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        return bytes;
    }
}
