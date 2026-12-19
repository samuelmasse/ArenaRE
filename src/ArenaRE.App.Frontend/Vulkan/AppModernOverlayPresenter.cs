namespace ArenaRE;

/// <summary>Composites the crisp 320x200 transparent HUD, weapon, modal, and cursor overlay onto the Modern Vulkan swapchain.</summary>
[App]
public unsafe class AppModernOverlayPresenter(
    VulkanFrameContext frameContext,
    AppVk vk,
    AppVulkanPipelineBuilder imageBuilder,
    AppModernPipelines pipelines)
{
    private const uint OverlayWidth = AppVulkanPresenter.ClassicWidth;
    private const uint OverlayHeight = AppVulkanPresenter.ClassicHeight;
    private const float HudTopFraction = 147f / 200f;

    private readonly VulkanBuffer[] stagingBuffers = new VulkanBuffer[VulkanGraphicsSession.FramesInFlight];
    private OverlayState state;

    /// <summary>Gets whether the Modern overlay GPU image and descriptor set are ready.</summary>
    public bool IsInitialized => !state.Image.Image.IsNull;

    /// <summary>Allocates the 320x200 RGBA8 overlay image, staging ring, and descriptor set on <see cref="AppVk"/>.</summary>
    public void EnsureInitialized()
    {
        if (IsInitialized || frameContext == null || vk == null)
            return;

        pipelines.EnsureLoaded();
        (state.Image, state.ImageView) = imageBuilder.CreateSampledImage((OverlayWidth, OverlayHeight), VkFormat.R8g8b8a8Unorm);
        state.Layout = VkImageLayout.Undefined;

        var byteCount = (ulong)OverlayWidth * OverlayHeight * 4ul;

        for (var i = 0; i < stagingBuffers.Length; i++)
            stagingBuffers[i] = vk.CreateBuffer(byteCount, VkBufferUsageFlags.TransferSrc, VulkanMemoryUsage.CpuToGpu);

        var poolSize = new VkDescriptorPoolSize { Type = VkDescriptorType.SampledImage, DescriptorCount = 2 };
        var poolInfo = new VkDescriptorPoolCreateInfo { MaxSets = 1, PoolSizeCount = 1, PPoolSizes = &poolSize };
        state.DescriptorPool = vk.CreateDescriptorPool(in poolInfo);

        var layout = pipelines.Handles.OverlaySetLayout;
        var allocInfo = new VkDescriptorSetAllocateInfo
        {
            DescriptorPool = state.DescriptorPool,
            DescriptorSetCount = 1,
            PSetLayouts = &layout,
        };
        VkDescriptorSet set = default;
        vk.Vk.AllocateDescriptorSets(vk.Device, &allocInfo, &set).EnsureSuccess("vkAllocateDescriptorSets");
        state.DescriptorSet = set;

        var imgInfo = new VkDescriptorImageInfo
        {
            ImageView = state.ImageView,
            ImageLayout = VkImageLayout.ShaderReadOnlyOptimal,
        };
        var write = new VkWriteDescriptorSet
        {
            DstSet = set,
            DstBinding = 0,
            DescriptorCount = 1,
            DescriptorType = VkDescriptorType.SampledImage,
            PImageInfo = &imgInfo,
        };
        vk.Vk.UpdateDescriptorSets(vk.Device, 1, &write, 0, null);
    }

    /// <summary>Uploads <paramref name="overlayRgba"/> (320x200 RGBA8) and alpha-blends it over the active swapchain image.</summary>
    public void CompositeOverlay(ReadOnlySpan<uint> overlayRgba, Vec4 wingTint, bool drawWidescreenWings) =>
        CompositeOverlay(overlayRgba, wingTint, drawWidescreenWings, HudTopFraction);

    /// <summary>Uploads <paramref name="overlayRgba"/> (320x200 RGBA8) and alpha-blends it with a custom bottom-panel split.</summary>
    public void CompositeOverlay(
        ReadOnlySpan<uint> overlayRgba,
        Vec4 wingTint,
        bool drawWidescreenWings,
        float hudTopFraction)
    {
        if (frameContext == null || !frameContext.IsFrameActive)
            return;

        if (!IsInitialized)
            EnsureInitialized();

        var slot = frameContext.FrameIndex;
        var dst = new Span<uint>((void*)stagingBuffers[slot].MappedPointer, (int)(OverlayWidth * OverlayHeight));
        overlayRgba[..dst.Length].CopyTo(dst);

        var cmd = frameContext.CommandBuffer;
        UploadOverlayImage(cmd, stagingBuffers[slot].Buffer);
        RecordCompositePass(cmd, wingTint, drawWidescreenWings, hudTopFraction);
    }

    private void UploadOverlayImage(VkCommandBuffer cmd, VkBuffer staging)
    {
        var api = vk.Vk;
        Transition(api, cmd, state.Image.Image, state.Layout, VkImageLayout.TransferDstOptimal);
        var copy = new VkBufferImageCopy
        {
            ImageSubresource = new() { AspectMask = VkImageAspectFlags.Color, LayerCount = 1 },
            ImageExtent = new() { Width = OverlayWidth, Height = OverlayHeight, Depth = 1 },
        };
        api.CmdCopyBufferToImage(cmd, staging, state.Image.Image, VkImageLayout.TransferDstOptimal, 1, &copy);
        Transition(api, cmd, state.Image.Image, VkImageLayout.TransferDstOptimal, VkImageLayout.ShaderReadOnlyOptimal);
        state.Layout = VkImageLayout.ShaderReadOnlyOptimal;
    }

    private void RecordCompositePass(VkCommandBuffer cmd, Vec4 wingTint, bool drawWidescreenWings, float hudTopFraction)
    {
        frameContext.EnsureColorAttachmentLayout();
        var extent = frameContext.Extent;
        var colorAttach = new VkRenderingAttachmentInfo
        {
            ImageView = frameContext.ColorImageView,
            ImageLayout = VkImageLayout.ColorAttachmentOptimal,
            LoadOp = VkAttachmentLoadOp.Load,
            StoreOp = VkAttachmentStoreOp.Store,
        };
        var renderInfo = new VkRenderingInfo
        {
            RenderArea = new() { Offset = default, Extent = extent },
            LayerCount = 1,
            ColorAttachmentCount = 1,
            PColorAttachments = &colorAttach,
        };

        var api = vk.Vk;
        api.CmdBeginRendering(cmd, &renderInfo);
        BindViewportAndScissor(api, cmd, extent);

        var h = pipelines.Handles;
        var descSet = state.DescriptorSet;
        api.CmdBindPipeline(cmd, VkPipelineBindPoint.Graphics, h.OverlayPipeline);
        api.CmdBindDescriptorSets(cmd, VkPipelineBindPoint.Graphics, h.OverlayPipelineLayout, 0, 1, &descSet, 0, null);
        var push = new ArenaOverlayPushConstants
        {
            DestRect = ComputeDestRect(extent),
            OverlaySize = (OverlayWidth, OverlayHeight),
            HudTopFrac = hudTopFraction,
            Flags = drawWidescreenWings ? 1u : 0u,
            WingTint = wingTint,
        };
        api.CmdPushConstants(
            cmd,
            h.OverlayPipelineLayout,
            VkShaderStageFlags.Fragment,
            0,
            (uint)sizeof(ArenaOverlayPushConstants),
            &push);
        api.CmdDraw(cmd, 3, 1, 0, 0);
        api.CmdEndRendering(cmd);
        frameContext.MarkRendered();
    }

    private static void BindViewportAndScissor(Vk api, VkCommandBuffer cmd, VkExtent2D extent)
    {
        var vp = new VkViewport { X = 0f, Y = 0f, Width = extent.Width, Height = extent.Height, MinDepth = 0f, MaxDepth = 1f };
        var sc = new VkRect2D { Offset = default, Extent = extent };
        api.CmdSetViewport(cmd, 0, 1, &vp);
        api.CmdSetScissor(cmd, 0, 1, &sc);
    }

    private static void Transition(Vk api, VkCommandBuffer cmd, VkImage image, VkImageLayout oldLayout, VkImageLayout newLayout)
    {
        var (srcStage, srcAccess) = oldLayout == VkImageLayout.ShaderReadOnlyOptimal
            ? (VkPipelineStageFlags.FragmentShader, VkAccessFlags.ShaderRead)
            : oldLayout == VkImageLayout.TransferDstOptimal
                ? (VkPipelineStageFlags.Transfer, VkAccessFlags.TransferWrite)
                : (VkPipelineStageFlags.TopOfPipe, VkAccessFlags.None);
        var (dstStage, dstAccess) = newLayout == VkImageLayout.TransferDstOptimal
            ? (VkPipelineStageFlags.Transfer, VkAccessFlags.TransferWrite)
            : (VkPipelineStageFlags.FragmentShader, VkAccessFlags.ShaderRead);
        var barrier = new VkImageMemoryBarrier
        {
            SrcAccessMask = srcAccess,
            DstAccessMask = dstAccess,
            OldLayout = oldLayout,
            NewLayout = newLayout,
            SrcQueueFamilyIndex = uint.MaxValue,
            DstQueueFamilyIndex = uint.MaxValue,
            Image = image,
            SubresourceRange = new() { AspectMask = VkImageAspectFlags.Color, LevelCount = 1, LayerCount = 1 },
        };
        api.CmdPipelineBarrier(cmd, srcStage, dstStage, VkDependencyFlags.None, 0, null, 0, null, 1, &barrier);
    }

    private static Vec4 ComputeDestRect(VkExtent2D extent)
    {
        var windowAspect = (float)Math.Max(1u, extent.Width) / Math.Max(1u, extent.Height);
        var targetAspect = AppVulkanPresenter.ClassicDisplayAspect;

        if (windowAspect > targetAspect)
        {
            var widthFrac = targetAspect / windowAspect;
            var margin = (1f - widthFrac) * 0.5f;
            return (margin, 0f, 1f - margin, 1f);
        }

        var heightFrac = windowAspect / targetAspect;
        var vMargin = (1f - heightFrac) * 0.5f;
        return (0f, vMargin, 1f, 1f - vMargin);
    }

    private struct OverlayState
    {
        public VulkanImage Image;
        public VkImageView ImageView;
        public VkImageLayout Layout;
        public VkDescriptorPool DescriptorPool;
        public VkDescriptorSet DescriptorSet;
    }
}
