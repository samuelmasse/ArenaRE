namespace ArenaRE;

/// <summary>Composites the crisp 320x200 transparent HUD, weapon, modal, and optional full-window cursor onto Vulkan.</summary>
[App]
public unsafe class AppModernOverlayPresenter(
    VulkanFrameContext frameContext,
    AppVk vk,
    AppVulkanPipelineBuilder imageBuilder,
    AppModernPipelines pipelines)
{
    /// <summary>Push-constant flag enabling styled stone side wings flanking the bottom HUD panel.</summary>
    public const uint FlagWidescreenWings = 1u;

    /// <summary>Push-constant flag extending bottom-viewport boat prow gunwales across widescreen margins.</summary>
    public const uint FlagExtendBoatEdges = 2u;

    /// <summary>Floating software cursor overlay texture dimension in classic pixels.</summary>
    public const uint CursorTextureSize = 32u;

    private const uint OverlayWidth = AppVulkanPresenter.ClassicWidth;
    private const uint OverlayHeight = AppVulkanPresenter.ClassicHeight;
    private const float HudTopFraction = 147f / 200f;

    private readonly VulkanBuffer[] stagingBuffers = new VulkanBuffer[VulkanGraphicsSession.FramesInFlight];
    private readonly VulkanBuffer[] cursorStagingBuffers = new VulkanBuffer[VulkanGraphicsSession.FramesInFlight];
    private OverlayState state;

    /// <summary>Gets whether the Modern overlay GPU images and descriptor sets are ready.</summary>
    public bool IsInitialized => !state.Main.Image.Image.IsNull;

    /// <summary>Allocates the 320x200 overlay and 32x32 cursor RGBA8 images, staging rings, and descriptor sets.</summary>
    public void EnsureInitialized()
    {
        if (IsInitialized || frameContext == null || vk == null)
            return;

        pipelines.EnsureLoaded();
        AllocateOverlaySlot(ref state.Main, stagingBuffers, (OverlayWidth, OverlayHeight));
        AllocateOverlaySlot(ref state.Cursor, cursorStagingBuffers, (CursorTextureSize, CursorTextureSize));

        var poolSize = new VkDescriptorPoolSize { Type = VkDescriptorType.SampledImage, DescriptorCount = 2 };
        var poolInfo = new VkDescriptorPoolCreateInfo { MaxSets = 2, PoolSizeCount = 1, PPoolSizes = &poolSize };
        state.DescriptorPool = vk.CreateDescriptorPool(in poolInfo);

        state.Main.DescriptorSet = AllocateAndWriteSet(state.Main.ImageView);
        state.Cursor.DescriptorSet = AllocateAndWriteSet(state.Cursor.ImageView);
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

        var destRect = AppVulkanPresenter.ComputeClassicDestRect(frameContext.Extent);
        var flags = drawWidescreenWings ? FlagWidescreenWings : 0u;
        CompositeOverlay(overlayRgba, destRect, wingTint, flags, hudTopFraction, [], Vec4.Zero);
    }

    /// <summary>Uploads the overlay and optional 32x32 floating cursor and composites both inside one Vulkan render pass.</summary>
    public void CompositeOverlay(
        ReadOnlySpan<uint> overlayRgba,
        Vec4 destRect,
        Vec4 wingTint,
        uint flags,
        float hudTopFraction,
        ReadOnlySpan<uint> cursorRgba,
        Vec4 cursorDestRect)
    {
        if (frameContext == null || !frameContext.IsFrameActive)
            return;

        if (!IsInitialized)
            EnsureInitialized();

        var slot = frameContext.FrameIndex;
        var dst = new Span<uint>((void*)stagingBuffers[slot].MappedPointer, (int)(OverlayWidth * OverlayHeight));
        overlayRgba[..dst.Length].CopyTo(dst);

        var cmd = frameContext.CommandBuffer;
        UploadImage(cmd, stagingBuffers[slot].Buffer, ref state.Main, (OverlayWidth, OverlayHeight));

        var hasCursor = cursorRgba.Length >= (int)(CursorTextureSize * CursorTextureSize);

        if (hasCursor)
        {
            var curDst = new Span<uint>(
                (void*)cursorStagingBuffers[slot].MappedPointer, (int)(CursorTextureSize * CursorTextureSize));
            cursorRgba[..curDst.Length].CopyTo(curDst);
            UploadImage(cmd, cursorStagingBuffers[slot].Buffer, ref state.Cursor, (CursorTextureSize, CursorTextureSize));
        }

        RecordCompositePass(cmd, destRect, wingTint, flags, hudTopFraction, hasCursor, cursorDestRect);
    }

    /// <summary>Computes a bottom-anchored 4:3 destination rect so full-height overlays never float on narrow windows.</summary>
    public static Vec4 ComputeBottomAnchoredDestRect(VkExtent2D extent)
    {
        var windowAspect = (float)Math.Max(1u, extent.Width) / Math.Max(1u, extent.Height);
        var targetAspect = AppVulkanPresenter.ClassicDisplayAspect;

        if (windowAspect >= targetAspect)
        {
            var widthFrac = targetAspect / windowAspect;
            var margin = (1f - widthFrac) * 0.5f;
            return (margin, 0f, 1f - margin, 1f);
        }

        var heightFrac = windowAspect / targetAspect;
        return (0f, 1f - heightFrac, 1f, 1f);
    }

    /// <summary>Computes the swapchain UV rectangle for a 32x32 cursor anchored at <paramref name="viewportCursorPos"/>.</summary>
    public static Vec4 ComputeCursorDestRect(VkExtent2D extent, Vec2i viewportCursorPos)
    {
        var baseRect = AppVulkanPresenter.ComputeClassicDestRect(extent);
        var pxW = (baseRect.Z - baseRect.X) / OverlayWidth;
        var pxH = (baseRect.W - baseRect.Y) / OverlayHeight;
        var left = baseRect.X + viewportCursorPos.X * pxW;
        var top = baseRect.Y + viewportCursorPos.Y * pxH;
        return (left, top, left + CursorTextureSize * pxW, top + CursorTextureSize * pxH);
    }

    private void AllocateOverlaySlot(ref OverlayImageSlot slot, VulkanBuffer[] ring, Vec2u size)
    {
        (slot.Image, slot.ImageView) = imageBuilder.CreateSampledImage(size, VkFormat.R8g8b8a8Unorm);
        slot.Layout = VkImageLayout.Undefined;
        var byteCount = (ulong)size.X * size.Y * 4ul;

        for (var i = 0; i < ring.Length; i++)
            ring[i] = vk.CreateBuffer(byteCount, VkBufferUsageFlags.TransferSrc, VulkanMemoryUsage.CpuToGpu);
    }

    private VkDescriptorSet AllocateAndWriteSet(VkImageView imageView)
    {
        var layout = pipelines.Handles.OverlaySetLayout;
        var allocInfo = new VkDescriptorSetAllocateInfo
        {
            DescriptorPool = state.DescriptorPool,
            DescriptorSetCount = 1,
            PSetLayouts = &layout,
        };
        VkDescriptorSet set = default;
        vk.Vk.AllocateDescriptorSets(vk.Device, &allocInfo, &set).EnsureSuccess("vkAllocateDescriptorSets");

        var imgInfo = new VkDescriptorImageInfo
        {
            ImageView = imageView,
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
        return set;
    }

    private void UploadImage(VkCommandBuffer cmd, VkBuffer staging, ref OverlayImageSlot slot, Vec2u size)
    {
        var api = vk.Vk;
        Transition(api, cmd, slot.Image.Image, slot.Layout, VkImageLayout.TransferDstOptimal);
        var copy = new VkBufferImageCopy
        {
            ImageSubresource = new() { AspectMask = VkImageAspectFlags.Color, LayerCount = 1 },
            ImageExtent = new() { Width = size.X, Height = size.Y, Depth = 1 },
        };
        api.CmdCopyBufferToImage(cmd, staging, slot.Image.Image, VkImageLayout.TransferDstOptimal, 1, &copy);
        Transition(api, cmd, slot.Image.Image, VkImageLayout.TransferDstOptimal, VkImageLayout.ShaderReadOnlyOptimal);
        slot.Layout = VkImageLayout.ShaderReadOnlyOptimal;
    }

    private void RecordCompositePass(
        VkCommandBuffer cmd,
        Vec4 destRect,
        Vec4 wingTint,
        uint flags,
        float hudTopFraction,
        bool hasCursor,
        Vec4 cursorDestRect)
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
        api.CmdBindPipeline(cmd, VkPipelineBindPoint.Graphics, h.OverlayPipeline);
        DrawOverlayQuad(
            api, cmd, h.OverlayPipelineLayout, state.Main.DescriptorSet, destRect,
            (OverlayWidth, OverlayHeight), hudTopFraction, flags, wingTint);

        if (hasCursor)
        {
            DrawOverlayQuad(
                api, cmd, h.OverlayPipelineLayout, state.Cursor.DescriptorSet, cursorDestRect,
                (CursorTextureSize, CursorTextureSize), 1f, 0u, Vec4.Zero);
        }

        api.CmdEndRendering(cmd);
        frameContext.MarkRendered();
    }

    private static void DrawOverlayQuad(
        Vk api,
        VkCommandBuffer cmd,
        VkPipelineLayout layout,
        VkDescriptorSet descSet,
        Vec4 destRect,
        Vec2u size,
        float hudTopFrac,
        uint flags,
        Vec4 wingTint)
    {
        api.CmdBindDescriptorSets(cmd, VkPipelineBindPoint.Graphics, layout, 0, 1, &descSet, 0, null);
        var push = new ArenaOverlayPushConstants
        {
            DestRect = destRect,
            OverlaySize = size,
            HudTopFrac = hudTopFrac,
            Flags = flags,
            WingTint = wingTint,
        };
        api.CmdPushConstants(cmd, layout, VkShaderStageFlags.Fragment, 0, (uint)sizeof(ArenaOverlayPushConstants), &push);
        api.CmdDraw(cmd, 3, 1, 0, 0);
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

    private struct OverlayImageSlot
    {
        public VulkanImage Image;
        public VkImageView ImageView;
        public VkImageLayout Layout;
        public VkDescriptorSet DescriptorSet;
    }

    private struct OverlayState
    {
        public OverlayImageSlot Main;
        public OverlayImageSlot Cursor;
        public VkDescriptorPool DescriptorPool;
    }
}
