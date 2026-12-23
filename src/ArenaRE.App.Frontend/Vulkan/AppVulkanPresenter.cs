namespace ArenaRE;

/// <summary>Presents 320x200 8-bit palette-indexed Arena framebuffers over Vulkan 1.3 with zero per-frame GPU stalls.</summary>
[App]
public unsafe class AppVulkanPresenter(
    VulkanFrameContext frameContext,
    AppVk vk,
    AppVulkanPipelineBuilder pipelineBuilder)
{
    /// <summary>Classic horizontal framebuffer resolution in pixels.</summary>
    public const uint ClassicWidth = 320u;

    /// <summary>Classic vertical framebuffer resolution in pixels.</summary>
    public const uint ClassicHeight = 200u;

    /// <summary>Number of VGA DAC palette color entries.</summary>
    public const uint PaletteColorCount = 256u;

    /// <summary>Classic 4:3 CRT display aspect ratio.</summary>
    public const float ClassicDisplayAspect = 4f / 3f;

    private readonly VulkanBuffer[] indexStaging = new VulkanBuffer[VulkanGraphicsSession.FramesInFlight];
    private readonly VulkanBuffer[] paletteStaging = new VulkanBuffer[VulkanGraphicsSession.FramesInFlight];
    private AppVulkanPresenterState state;

    /// <summary>Gets the current indexed framebuffer dimensions in pixels.</summary>
    public Vec2u FramebufferSize => state.FbSize;

    /// <summary>Gets whether the presentation pipeline has been loaded.</summary>
    public bool IsLoaded => !state.IndexImage.Image.IsNull;

    /// <summary>Raised on every <see cref="Present(ReadOnlySpan{byte}, ReadOnlySpan{byte}, float)"/> call.</summary>
    public event HeadlessPresentCallback? FramePresented;

    /// <summary>Allocates the presentation pipeline, 256x1 RGBA8 palette LUT, and 320x200 indexed framebuffer.</summary>
    public void Load()
    {
        state.Pipeline = pipelineBuilder.CreatePipeline(frameContext.ColorFormat);
        (state.PaletteImage, state.PaletteView) = pipelineBuilder.CreateSampledImage((PaletteColorCount, 1u), VkFormat.R8g8b8a8Unorm);

        for (var i = 0; i < paletteStaging.Length; i++)
            paletteStaging[i] = vk.CreateBuffer(PaletteColorCount * 4ul, VkBufferUsageFlags.TransferSrc, VulkanMemoryUsage.CpuToGpu);

        state.PaletteLayout = VkImageLayout.Undefined;
        ResizeFramebuffer((ClassicWidth, ClassicHeight));
    }

    /// <summary>Reallocates the indexed framebuffer image and per-frame staging slots for <paramref name="size"/>.</summary>
    public void ResizeFramebuffer(Vec2u size)
    {
        if (state.FbSize == size && !state.IndexImage.Image.IsNull)
            return;

        RetireFramebufferResources();
        state.FbSize = size;
        (state.IndexImage, state.IndexView) = pipelineBuilder.CreateSampledImage(size, VkFormat.R8Unorm);
        state.IndexLayout = VkImageLayout.Undefined;
        var byteCount = (ulong)size.X * size.Y;

        for (var i = 0; i < indexStaging.Length; i++)
            indexStaging[i] = vk.CreateBuffer(byteCount, VkBufferUsageFlags.TransferSrc, VulkanMemoryUsage.CpuToGpu);

        pipelineBuilder.UpdateDescriptorSet(state.Pipeline.DescriptorSet, state.IndexView, state.PaletteView);
    }

    /// <summary>Uploads <paramref name="framebuffer"/> pixels and live RGBA8 palette and records the Vulkan present pass.</summary>
    public void Present(ClassicFramebuffer framebuffer) =>
        Present(framebuffer.Pixels, framebuffer.PaletteRgba8, ClassicDisplayAspect);

    /// <summary>Presents <paramref name="framebuffer"/> with the active quantized fade from <paramref name="fade"/>.</summary>
    public void Present(ClassicFramebuffer framebuffer, ClassicPaletteFade fade)
    {
        var palette = fade.ResolvePaletteRgba8(framebuffer);
        Present(framebuffer.Pixels, palette, ClassicDisplayAspect);
    }

    /// <summary>Uploads <paramref name="indexedPixels"/> and <paramref name="paletteRgba8"/> and records the Vulkan present pass.</summary>
    public void Present(ReadOnlySpan<byte> indexedPixels, ReadOnlySpan<byte> paletteRgba8, float displayAspect)
    {
        FramePresented?.Invoke(indexedPixels, paletteRgba8);

        if (frameContext == null || !frameContext.IsFrameActive)
            return;

        var cmd = frameContext.CommandBuffer;
        var pixelCount = (int)(state.FbSize.X * state.FbSize.Y);
        var paletteByteCount = (int)(PaletteColorCount * 4u);
        var slot = frameContext.FrameIndex;
        indexedPixels[..pixelCount].CopyTo(new Span<byte>((void*)indexStaging[slot].MappedPointer, pixelCount));
        paletteRgba8[..paletteByteCount].CopyTo(new Span<byte>((void*)paletteStaging[slot].MappedPointer, paletteByteCount));

        UploadImage(cmd, indexStaging[slot].Buffer, state.IndexImage.Image, state.FbSize, ref state.IndexLayout);
        UploadImage(cmd, paletteStaging[slot].Buffer, state.PaletteImage.Image, (PaletteColorCount, 1u), ref state.PaletteLayout);
        RecordPresentPass(cmd, displayAspect);
    }

    /// <summary>Maps a window-space pointer position into classic 320x200 screen coordinates inside the 4:3 letterboxed rect.</summary>
    public static Vec2i MapWindowToClassic(Vec2 windowPosition, Vec2u canvasSize)
    {
        var width = Math.Max(1f, canvasSize.X);
        var height = Math.Max(1f, canvasSize.Y);
        var uv = new Vec2(windowPosition.X / width, windowPosition.Y / height);
        var extent = new VkExtent2D { Width = Math.Max(1u, canvasSize.X), Height = Math.Max(1u, canvasSize.Y) };
        var rect = ComputeDestRect(extent, ClassicDisplayAspect);
        var localX = (uv.X - rect.X) / Math.Max(0.0001f, rect.Z - rect.X);
        var localY = (uv.Y - rect.Y) / Math.Max(0.0001f, rect.W - rect.Y);
        var cx = Math.Clamp((int)(localX * ClassicWidth), 0, (int)ClassicWidth - 1);
        var cy = Math.Clamp((int)(localY * ClassicHeight), 0, (int)ClassicHeight - 1);
        return new(cx, cy);
    }

    /// <summary>Maps window pointer coordinates into classic, unclamped widescreen viewport, and 9-zone spaces.</summary>
    public static ModernClassicPointer MapWindowToModernClassic(Vec2 windowPosition, Vec2u canvasSize)
    {
        var width = Math.Max(1f, canvasSize.X);
        var height = Math.Max(1f, canvasSize.Y);
        var uv = new Vec2(Math.Clamp(windowPosition.X / width, 0f, 1f), Math.Clamp(windowPosition.Y / height, 0f, 1f));
        var extent = new VkExtent2D { Width = Math.Max(1u, canvasSize.X), Height = Math.Max(1u, canvasSize.Y) };
        var rect = ComputeDestRect(extent, ClassicDisplayAspect);
        var localX = (uv.X - rect.X) / Math.Max(0.0001f, rect.Z - rect.X);
        var localY = (uv.Y - rect.Y) / Math.Max(0.0001f, rect.W - rect.Y);
        var cx = Math.Clamp((int)(localX * ClassicWidth), 0, (int)ClassicWidth - 1);
        var cy = Math.Clamp((int)(localY * ClassicHeight), 0, (int)ClassicHeight - 1);
        var isWidescreen = (width / height) > ClassicDisplayAspect + 0.002f;

        if (!isWidescreen)
            return new(new(cx, cy), new(cx, cy), uv, ClassicWidth, false);

        var widthFrac = Math.Max(0.0001f, rect.Z - rect.X);
        var unclampedX = (int)MathF.Floor(localX * ClassicWidth);
        return new(new(cx, cy), new(unclampedX, cy), uv, ClassicWidth / widthFrac, true);
    }

    /// <summary>Computes the centered 4:3 destination rectangle in normalized swapchain UVs (left, top, right, bottom).</summary>
    public static Vec4 ComputeClassicDestRect(VkExtent2D extent) => ComputeDestRect(extent, ClassicDisplayAspect);

    private void RecordPresentPass(VkCommandBuffer cmd, float displayAspect)
    {
        frameContext.EnsureColorAttachmentLayout();
        var extent = frameContext.Extent;
        var clear = new VkClearValue();
        clear.Color.Float32[3] = 1f;
        var colorAttach = new VkRenderingAttachmentInfo
        {
            ImageView = frameContext.ColorImageView,
            ImageLayout = VkImageLayout.ColorAttachmentOptimal,
            LoadOp = VkAttachmentLoadOp.Clear,
            StoreOp = VkAttachmentStoreOp.Store,
            ClearValue = clear,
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
        var descSet = state.Pipeline.DescriptorSet;
        var layout = state.Pipeline.PipelineLayout;
        api.CmdBindPipeline(cmd, VkPipelineBindPoint.Graphics, state.Pipeline.Pipeline);
        api.CmdBindDescriptorSets(cmd, VkPipelineBindPoint.Graphics, layout, 0, 1, &descSet, 0, null);
        var push = new ArenaPresentPushConstants
        {
            DestRect = ComputeDestRect(extent, displayAspect),
            FramebufferSize = state.FbSize,
        };
        api.CmdPushConstants(cmd, layout, VkShaderStageFlags.Fragment, 0, (uint)sizeof(ArenaPresentPushConstants), &push);
        api.CmdDraw(cmd, 3, 1, 0, 0);
        api.CmdEndRendering(cmd);
        frameContext.MarkRendered();
    }

    private void UploadImage(
        VkCommandBuffer cmd,
        VkBuffer staging,
        VkImage image,
        Vec2u size,
        ref VkImageLayout layout)
    {
        var api = vk.Vk;
        Transition(api, cmd, image, layout, VkImageLayout.TransferDstOptimal);
        var copy = new VkBufferImageCopy
        {
            BufferOffset = 0,
            BufferRowLength = 0,
            BufferImageHeight = 0,
            ImageSubresource = new() { AspectMask = VkImageAspectFlags.Color, LayerCount = 1 },
            ImageOffset = default,
            ImageExtent = new() { Width = size.X, Height = size.Y, Depth = 1 },
        };
        api.CmdCopyBufferToImage(cmd, staging, image, VkImageLayout.TransferDstOptimal, 1, &copy);
        Transition(api, cmd, image, VkImageLayout.TransferDstOptimal, VkImageLayout.ShaderReadOnlyOptimal);
        layout = VkImageLayout.ShaderReadOnlyOptimal;
    }

    private void RetireFramebufferResources()
    {
        if (!state.IndexView.IsNull)
            vk.Retire(state.IndexView);

        if (!state.IndexImage.Image.IsNull)
            vk.Retire(state.IndexImage);

        for (var i = 0; i < indexStaging.Length; i++)
        {
            if (!indexStaging[i].Buffer.IsNull)
                vk.Retire(indexStaging[i]);

            indexStaging[i] = default;
        }
    }

    private static void BindViewportAndScissor(Vk api, VkCommandBuffer cmd, VkExtent2D extent)
    {
        var viewport = new VkViewport
        {
            X = 0f,
            Y = 0f,
            Width = extent.Width,
            Height = extent.Height,
            MinDepth = 0f,
            MaxDepth = 1f,
        };
        var scissor = new VkRect2D { Offset = default, Extent = extent };
        api.CmdSetViewport(cmd, 0, 1, &viewport);
        api.CmdSetScissor(cmd, 0, 1, &scissor);
    }

    private static void Transition(
        Vk api, VkCommandBuffer cmd, VkImage image, VkImageLayout oldLayout, VkImageLayout newLayout)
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

    private static Vec4 ComputeDestRect(VkExtent2D extent, float targetAspect)
    {
        var windowAspect = (float)Math.Max(1u, extent.Width) / Math.Max(1u, extent.Height);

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
}
