namespace ArenaRE;

/// <summary>Native-resolution widescreen Vulkan 1.3 3D renderer orchestrating sky, voxel world, sprites, and HUD overlay.</summary>
[Level]
public unsafe class LevelModernRenderer(
    VulkanFrameContext frameContext,
    LevelVk vk,
    AppRenderSettings renderSettings,
    AppModernPipelines pipelines,
    AppModernOverlayPresenter overlayPresenter,
    LevelClassicLightEngine lightEngine,
    LevelClassicSkyRenderer skyRenderer,
    LevelVulkanSceneTarget sceneTarget,
    LevelVulkanAssets assets,
    LevelRenderSnapshot snapshot,
    LevelVulkanWorldBuilder worldBuilder,
    LevelVulkanSpriteBuilder spriteBuilder,
    LevelVulkanSkyBuilder skyBuilder,
    LevelModernOverlayBuilder overlayBuilder)
{
    private VertexRingSet rings;

    /// <summary>Gets whether the active Vulkan frame context supports Modern 3D rendering.</summary>
    public bool CanRender => frameContext != null && frameContext.IsFrameActive && vk != null;

    /// <summary>Gets whether the player's weapon is currently drawn for first-person overlay rendering.</summary>
    public bool IsWeaponDrawn => snapshot.IsWeaponDrawn;

    /// <summary>Sets or clears zero-latency Modern UI camera yaw and true 3D vertical pitch angle in radians.</summary>
    public void SetLiveCameraLook(float? headingSteps, float pitchRad) => snapshot.SetLiveCameraLook(headingSteps, pitchRad);

    /// <summary>Resets sub-tick interpolation history after a level load, floor change, or teleport.</summary>
    public void ResetInterpolation(bool resetPitch = true) => snapshot.Reset(resetPitch);

    /// <summary>Captures pre-tick camera, door, actor, and projectile state for smooth sub-tick interpolation.</summary>
    public void CapturePreTickSnapshot() => snapshot.CapturePreTick();

    /// <summary>Renders the full-resolution widescreen Vulkan 3D scene and composites the crisp HUD/modal/cursor overlay.</summary>
    public void RenderFrame(
        in ModernOverlayFrameInput overlayInput,
        ReadOnlySpan<byte> modalSourcePixels,
        ReadOnlySpan<byte> preModalWorldPixels,
        ReadOnlySpan<byte> dissolveRevealMask,
        ReadOnlySpan<byte> paletteRgba8,
        int detailRings,
        float interpAlpha)
    {
        var isOpaqueFullScreen = overlayInput.PresentOpaqueFramebuffer
            || (overlayInput.IsModalOpen && overlayInput.IsFullViewportModal && !overlayInput.IsDissolving);
        var effectiveBlank = overlayInput.BlankViewport || isOpaqueFullScreen;

        if (!TryRenderScenePass(
            paletteRgba8, detailRings, interpAlpha, effectiveBlank, out var swapExtent, out var compassHeading))
            return;

        var isWidescreen = swapExtent.Width * 3u > swapExtent.Height * 4u + 4u;
        var useFloatingCursor = isWidescreen && overlayInput.DrawCursor && !isOpaqueFullScreen;
        var wingTint = overlayBuilder.Build(
            in overlayInput, modalSourcePixels, preModalWorldPixels, dissolveRevealMask, paletteRgba8,
            compassHeading, useFloatingCursor);
        var flags = (isWidescreen && !isOpaqueFullScreen ? AppModernOverlayPresenter.FlagWidescreenWings : 0u)
            | (isWidescreen && !effectiveBlank && overlayInput.ExtendBoatEdges && overlayInput.DrawWeapon && !overlayInput.IsModalOpen
                ? AppModernOverlayPresenter.FlagExtendBoatEdges
                : 0u);
        var destRect = AppVulkanPresenter.ComputeClassicDestRect(swapExtent);
        var hudTopFrac = LevelClassicHudRenderer.HudTopY / (float)ClassicFramebuffer.Height;
        ReadOnlySpan<uint> cursorRgba = [];
        var cursorDestRect = Vec4.Zero;

        if (useFloatingCursor && overlayBuilder.BuildCursorOverlay(overlayInput.ViewportCursorPos.Y, overlayInput.CursorRegion))
        {
            cursorRgba = overlayBuilder.CursorRgba;
            cursorDestRect = AppModernOverlayPresenter.ComputeCursorDestRect(swapExtent, overlayInput.ViewportCursorPos);
        }

        overlayPresenter.CompositeOverlay(
            overlayBuilder.OverlayRgba, destRect, wingTint, flags, hudTopFrac, cursorRgba, cursorDestRect);
    }

    /// <summary>Renders the frozen Modern 3D scene and composites a level-scoped subscreen overlay (NPC talk or shop).</summary>
    public void RenderSubscreenFrame(
        in ModernSubscreenOverlayInput overlayInput,
        ReadOnlySpan<byte> cleanBackdropPixels,
        ReadOnlySpan<byte> dissolveFromPixels,
        ReadOnlySpan<byte> dissolveToPixels,
        ReadOnlySpan<byte> dissolveRevealMask,
        ReadOnlySpan<byte> paletteRgba8,
        int detailRings)
    {
        if (!TryRenderScenePass(paletteRgba8, detailRings, 0f, overlayInput.BlankViewport, out var swapExtent, out var compassHeading))
            return;

        var wingTint = overlayBuilder.BuildSubscreen(
            in overlayInput,
            cleanBackdropPixels,
            dissolveFromPixels,
            dissolveToPixels,
            dissolveRevealMask,
            paletteRgba8,
            compassHeading,
            snapshot.IsWeaponDrawn);
        var isWidescreen = swapExtent.Width * 3u > swapExtent.Height * 4u + 4u;
        var hudTopFrac = Math.Clamp(overlayInput.BottomPanelTopY, 0, ClassicFramebuffer.Height) / (float)ClassicFramebuffer.Height;
        overlayPresenter.CompositeOverlay(overlayBuilder.OverlayRgba, wingTint, isWidescreen, hudTopFrac);
    }

    /// <summary>Renders the full 100%-height widescreen 3D scene for Modern UI with optional first-person weapon overlay.</summary>
    public void RenderModernUiScene(
        ReadOnlySpan<byte> paletteRgba8,
        int detailRings,
        float interpAlpha,
        bool blankViewport,
        bool drawLiveOverlays,
        bool drawWeapon) =>
        RenderModernUiScene(paletteRgba8, detailRings, interpAlpha, blankViewport, drawLiveOverlays, drawWeapon, false);

    /// <summary>Renders the full 100%-height widescreen 3D scene for Modern UI with bottom-anchored weapon or boat overlay.</summary>
    public void RenderModernUiScene(
        ReadOnlySpan<byte> paletteRgba8,
        int detailRings,
        float interpAlpha,
        bool blankViewport,
        bool drawLiveOverlays,
        bool drawWeapon,
        bool extendBoatEdges)
    {
        if (!TryRenderScenePass(paletteRgba8, detailRings, interpAlpha, blankViewport, true, out var swapExtent, out _))
            return;

        if (!blankViewport && overlayBuilder.BuildWeaponOnly(paletteRgba8, drawLiveOverlays, drawWeapon))
        {
            var isWidescreen = swapExtent.Width * 3u > swapExtent.Height * 4u + 4u;
            var destRect = AppModernOverlayPresenter.ComputeBottomAnchoredDestRect(swapExtent);
            var flags = isWidescreen && extendBoatEdges ? AppModernOverlayPresenter.FlagExtendBoatEdges : 0u;
            overlayPresenter.CompositeOverlay(overlayBuilder.OverlayRgba, destRect, Vec4.Zero, flags, 1f, [], Vec4.Zero);
        }
    }

    private bool TryRenderScenePass(
        ReadOnlySpan<byte> paletteRgba8,
        int detailRings,
        float interpAlpha,
        bool blankViewport,
        out VkExtent2D swapExtent,
        out int compassHeading) =>
        TryRenderScenePass(paletteRgba8, detailRings, interpAlpha, blankViewport, false, out swapExtent, out compassHeading);

    private bool TryRenderScenePass(
        ReadOnlySpan<byte> paletteRgba8,
        int detailRings,
        float interpAlpha,
        bool blankViewport,
        bool fullHeight,
        out VkExtent2D swapExtent,
        out int compassHeading)
    {
        swapExtent = default;
        compassHeading = 0;

        if (!CanRender)
            return false;

        swapExtent = frameContext.Extent;

        if (swapExtent.Width == 0 || swapExtent.Height == 0)
            return false;

        EnsureVertexRings();
        assets.EnsureReady();

        var slot = frameContext.FrameIndex;
        var camera = snapshot.ComputeInterpolatedCamera(interpAlpha);
        var renderScale = renderSettings.RenderScale;
        var scaled = renderScale != AppRenderSettings.DefaultRenderScale;
        var targetExtent = scaled ? LevelVulkanSceneTarget.ComputeScaledExtent(swapExtent, renderScale) : swapExtent;

        var (vpRect, focalX, focalY) = LevelVulkanSceneMath.ComputeViewport(targetExtent, fullHeight);
        var viewProj = LevelVulkanSceneMath.BuildViewProjection(in camera, focalX, focalY);
        var hurtTint = ComputeHurtTint();

        var lightCount = assets.UploadPerFrameLighting(slot, paletteRgba8, camera.CamX, camera.CamZ);
        worldBuilder.Build(in camera, detailRings, interpAlpha, out var maxDrawDist);
        spriteBuilder.Build(in camera, maxDrawDist, interpAlpha);
        var skyPush = skyBuilder.Build(
            in camera, focalX, focalY, hurtTint,
            worldBuilder.ActiveChasmTexId, worldBuilder.ActiveChasmShadeRow, worldBuilder.ActiveChasmSurfaceUp);
        var worldPush = LevelVulkanSceneMath.BuildWorldPushConstants(
            lightEngine, assets, in camera, viewProj, lightCount, maxDrawDist, hurtTint, interpAlpha);

        var uploaded = UploadVertexStreams(slot);
        var cmd = frameContext.CommandBuffer;
        var (colorView, depthView) = sceneTarget.AcquireAttachments(cmd, targetExtent, scaled);

        RecordScenePass(
            cmd, slot, colorView, depthView, targetExtent, vpRect, in skyPush, in worldPush, in uploaded, blankViewport);

        if (scaled)
            sceneTarget.BlitToSwapchain(cmd, swapExtent, renderScale);
        else frameContext.MarkRendered();

        compassHeading = ((int)MathF.Round(camera.HeadingSteps)) & 0x1FF;
        return true;
    }

    private void EnsureVertexRings()
    {
        if (rings.Initialized)
            return;

        rings = new()
        {
            WorldOpaque = new(vk, 32768),
            WorldMasked = new(vk, 8192),
            SpriteOpaque = new(vk, 4096),
            SpriteTranslucent = new(vk, 1024),
            SkySprites = new(vk, 2048),
            WeatherSprites = new(vk, 4096),
            Initialized = true,
        };
    }

    private UploadedStreams UploadVertexStreams(int slot)
    {
        var (woBuf, woCnt) = rings.WorldOpaque.Upload(slot, worldBuilder.OpaqueVertices);
        var (wmBuf, wmCnt) = rings.WorldMasked.Upload(slot, worldBuilder.MaskedVertices);
        var (soBuf, soCnt) = rings.SpriteOpaque.Upload(slot, spriteBuilder.OpaqueVertices);
        var (stBuf, stCnt) = rings.SpriteTranslucent.Upload(slot, spriteBuilder.TranslucentVertices);
        var (skyBuf, skyCnt) = rings.SkySprites.Upload(slot, skyBuilder.SkyVertices);
        var (wBuf, wCnt) = rings.WeatherSprites.Upload(slot, skyBuilder.WeatherVertices);
        return new(woBuf, woCnt, wmBuf, wmCnt, soBuf, soCnt, stBuf, stCnt, skyBuf, skyCnt, wBuf, wCnt);
    }

    private void RecordScenePass(
        VkCommandBuffer cmd,
        int slot,
        VkImageView colorView,
        VkImageView depthView,
        VkExtent2D extent,
        Box2 vpRect,
        in ArenaSkyPushConstants skyPush,
        in ArenaWorldPushConstants worldPush,
        in UploadedStreams streams,
        bool blankViewport)
    {
        var api = vk.Vk;
        var clearColor = new VkClearValue();
        clearColor.Color.Float32[3] = 1f;
        var clearDepth = new VkClearValue { DepthStencil = new() { Depth = 1f, Stencil = 0 } };
        var colorAttach = new VkRenderingAttachmentInfo
        {
            ImageView = colorView,
            ImageLayout = VkImageLayout.ColorAttachmentOptimal,
            LoadOp = VkAttachmentLoadOp.Clear,
            StoreOp = VkAttachmentStoreOp.Store,
            ClearValue = clearColor,
        };
        var depthAttach = new VkRenderingAttachmentInfo
        {
            ImageView = depthView,
            ImageLayout = VkImageLayout.DepthAttachmentOptimal,
            LoadOp = VkAttachmentLoadOp.Clear,
            StoreOp = VkAttachmentStoreOp.Store,
            ClearValue = clearDepth,
        };
        var renderInfo = new VkRenderingInfo
        {
            RenderArea = new() { Offset = default, Extent = extent },
            LayerCount = 1,
            ColorAttachmentCount = 1,
            PColorAttachments = &colorAttach,
            PDepthAttachment = &depthAttach,
        };

        api.CmdBeginRendering(cmd, &renderInfo);

        if (!blankViewport)
        {
            LevelVulkanSceneTarget.BindViewportAndScissor(api, cmd, extent, vpRect);
            DrawAllSceneSubpasses(api, cmd, slot, in skyPush, in worldPush, in streams);
        }

        api.CmdEndRendering(cmd);
    }

    private void DrawAllSceneSubpasses(
        Vk api,
        VkCommandBuffer cmd,
        int slot,
        in ArenaSkyPushConstants skyPush,
        in ArenaWorldPushConstants worldPush,
        in UploadedStreams s)
    {
        var h = pipelines.Handles;
        var set = assets.GetSceneDescriptorSet(slot);
        var sceneStages = VkShaderStageFlags.Vertex | VkShaderStageFlags.Fragment;
        var localSkyPush = skyPush;
        var localWorldPush = worldPush;

        api.CmdBindPipeline(cmd, VkPipelineBindPoint.Graphics, h.SkyPipeline);
        api.CmdBindDescriptorSets(cmd, VkPipelineBindPoint.Graphics, h.SkyPipelineLayout, 0, 1, &set, 0, null);
        api.CmdPushConstants(cmd, h.SkyPipelineLayout, VkShaderStageFlags.Fragment, 0, (uint)sizeof(ArenaSkyPushConstants), &localSkyPush);
        api.CmdDraw(cmd, 3, 1, 0, 0);

        api.CmdBindDescriptorSets(cmd, VkPipelineBindPoint.Graphics, h.ScenePipelineLayout, 0, 1, &set, 0, null);
        api.CmdPushConstants(cmd, h.ScenePipelineLayout, sceneStages, 0, (uint)sizeof(ArenaWorldPushConstants), &localWorldPush);

        DrawVertexBuffer(api, cmd, h.SpriteSkyPipeline, s.SkyBuf, s.SkyCount);
        DrawVertexBuffer(api, cmd, h.WorldOpaquePipeline, s.WorldOpaqueBuf, s.WorldOpaqueCount);
        DrawVertexBuffer(api, cmd, h.WorldMaskedPipeline, s.WorldMaskedBuf, s.WorldMaskedCount);
        DrawVertexBuffer(api, cmd, h.SpriteOpaquePipeline, s.SpriteOpaqueBuf, s.SpriteOpaqueCount);
        DrawVertexBuffer(api, cmd, h.SpriteTranslucentPipeline, s.SpriteTransBuf, s.SpriteTransCount);
        DrawVertexBuffer(api, cmd, h.SpriteSkyPipeline, s.WeatherBuf, s.WeatherCount);
    }

    private Vec4 ComputeHurtTint() =>
        skyRenderer.IsHurtShakeActive && skyRenderer.HurtDisplayMode == LevelSkyConstants.HurtModeCrossHatch
            ? new(0.85f, 0.08f, 0.05f, 0.28f)
            : Vec4.Zero;

    private static void DrawVertexBuffer(Vk api, VkCommandBuffer cmd, VkPipeline pipeline, VkBuffer buffer, int count)
    {
        if (count <= 0 || buffer.IsNull)
            return;

        ulong offset = 0;
        api.CmdBindPipeline(cmd, VkPipelineBindPoint.Graphics, pipeline);
        api.CmdBindVertexBuffers(cmd, 0, 1, &buffer, &offset);
        api.CmdDraw(cmd, (uint)count, 1, 0, 0);
    }

    private struct VertexRingSet
    {
        public LevelVulkanVertexRing<GpuWorldVertex> WorldOpaque;
        public LevelVulkanVertexRing<GpuWorldVertex> WorldMasked;
        public LevelVulkanVertexRing<GpuSpriteVertex> SpriteOpaque;
        public LevelVulkanVertexRing<GpuSpriteVertex> SpriteTranslucent;
        public LevelVulkanVertexRing<GpuSpriteVertex> SkySprites;
        public LevelVulkanVertexRing<GpuSpriteVertex> WeatherSprites;
        public bool Initialized;
    }

    private readonly record struct UploadedStreams(
        VkBuffer WorldOpaqueBuf, int WorldOpaqueCount,
        VkBuffer WorldMaskedBuf, int WorldMaskedCount,
        VkBuffer SpriteOpaqueBuf, int SpriteOpaqueCount,
        VkBuffer SpriteTransBuf, int SpriteTransCount,
        VkBuffer SkyBuf, int SkyCount,
        VkBuffer WeatherBuf, int WeatherCount);
}
