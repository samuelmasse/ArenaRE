namespace ArenaRE;

/// <summary>Records Vulkan dynamic rendering commands for Modern sky, voxel world, sprites, and weather streams.</summary>
public static unsafe class LevelVulkanScenePassRecorder
{
    /// <summary>Records the full 3D scene pass into <paramref name="cmd"/> using the uploaded vertex rings.</summary>
    public static void RecordScenePass(
        Vk api, in AppModernPipelineHandles handles, VkDescriptorSet sceneSet, VkCommandBuffer cmd,
        VkImageView colorView, VkImageView depthView, VkExtent2D extent, Box2 vpRect,
        in ArenaSkyPushConstants skyPush, in ArenaWorldPushConstants worldPush,
        in UploadedSceneStreams streams, bool blankViewport)
    {
        var clearColor = new VkClearValue();
        clearColor.Color.Float32[3] = 1f;
        var clearDepth = new VkClearValue { DepthStencil = new() { Depth = 1f, Stencil = 0 } };
        var colorAttach = new VkRenderingAttachmentInfo
        {
            ImageView = colorView, ImageLayout = VkImageLayout.ColorAttachmentOptimal,
            LoadOp = VkAttachmentLoadOp.Clear, StoreOp = VkAttachmentStoreOp.Store, ClearValue = clearColor,
        };
        var depthAttach = new VkRenderingAttachmentInfo
        {
            ImageView = depthView, ImageLayout = VkImageLayout.DepthAttachmentOptimal,
            LoadOp = VkAttachmentLoadOp.Clear, StoreOp = VkAttachmentStoreOp.Store, ClearValue = clearDepth,
        };
        var renderInfo = new VkRenderingInfo
        {
            RenderArea = new() { Offset = default, Extent = extent },
            LayerCount = 1, ColorAttachmentCount = 1, PColorAttachments = &colorAttach, PDepthAttachment = &depthAttach,
        };

        api.CmdBeginRendering(cmd, &renderInfo);

        if (!blankViewport)
        {
            LevelVulkanSceneTarget.BindViewportAndScissor(api, cmd, extent, vpRect);
            DrawAllSceneSubpasses(api, in handles, sceneSet, cmd, in skyPush, in worldPush, in streams);
        }

        api.CmdEndRendering(cmd);
    }

    private static void DrawAllSceneSubpasses(
        Vk api, in AppModernPipelineHandles h, VkDescriptorSet sceneSet, VkCommandBuffer cmd,
        in ArenaSkyPushConstants skyPush, in ArenaWorldPushConstants worldPush, in UploadedSceneStreams s)
    {
        var set = sceneSet;
        var sceneStages = VkShaderStageFlags.Vertex | VkShaderStageFlags.Fragment;
        var localSkyPush = skyPush;
        var localWorldPush = worldPush;

        api.CmdBindPipeline(cmd, VkPipelineBindPoint.Graphics, h.Scene.SkyPipeline);
        api.CmdBindDescriptorSets(cmd, VkPipelineBindPoint.Graphics, h.Scene.SkyPipelineLayout, 0, 1, &set, 0, null);
        api.CmdPushConstants(
            cmd, h.Scene.SkyPipelineLayout, VkShaderStageFlags.Fragment, 0, (uint)sizeof(ArenaSkyPushConstants), &localSkyPush);
        api.CmdDraw(cmd, 3, 1, 0, 0);

        api.CmdBindDescriptorSets(cmd, VkPipelineBindPoint.Graphics, h.Scene.PipelineLayout, 0, 1, &set, 0, null);
        api.CmdPushConstants(cmd, h.Scene.PipelineLayout, sceneStages, 0, (uint)sizeof(ArenaWorldPushConstants), &localWorldPush);

        DrawVertexBuffer(api, cmd, h.Sprite.SkyPipeline, s.Sky);
        DrawVertexBuffer(api, cmd, h.Scene.WorldOpaquePipeline, s.WorldOpaque);
        DrawVertexBuffer(api, cmd, h.Scene.WorldMaskedPipeline, s.WorldMasked);
        DrawVertexBuffer(api, cmd, h.Sprite.OpaquePipeline, s.SpriteOpaque);
        DrawVertexBuffer(api, cmd, h.Sprite.TranslucentPipeline, s.SpriteTranslucent);
        DrawVertexBuffer(api, cmd, h.Sprite.SkyPipeline, s.Weather);
    }

    private static void DrawVertexBuffer(Vk api, VkCommandBuffer cmd, VkPipeline pipeline, (VkBuffer Buffer, int Count) stream)
    {
        if (stream.Count <= 0 || stream.Buffer.IsNull)
            return;

        ulong offset = 0;
        var buffer = stream.Buffer;
        api.CmdBindPipeline(cmd, VkPipelineBindPoint.Graphics, pipeline);
        api.CmdBindVertexBuffers(cmd, 0, 1, &buffer, &offset);
        api.CmdDraw(cmd, (uint)stream.Count, 1, 0, 0);
    }
}
