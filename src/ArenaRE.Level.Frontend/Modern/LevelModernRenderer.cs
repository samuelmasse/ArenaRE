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
    private const float NearPlane = 2f;
    private const float FarPlane = 16384f;
    private const float HudHeightFraction = LevelClassicHudRenderer.HudTopY / (float)ClassicFramebuffer.Height;
    private const float BaseFocalY = LevelRenderConstants.ProjScaleY / (LevelClassicHudRenderer.HudTopY * 0.5f);

    private VertexRingSet rings;

    /// <summary>Gets whether the active Vulkan frame context supports Modern 3D rendering.</summary>
    public bool CanRender => frameContext != null && frameContext.IsFrameActive && vk != null;

    /// <summary>Sets or clears zero-latency Modern UI camera yaw and vertical shear pitch.</summary>
    public void SetLiveCameraLook(float? headingSteps, float pitchShear) => snapshot.SetLiveCameraLook(headingSteps, pitchShear);

    /// <summary>Resets sub-tick interpolation history after a level load, floor change, or teleport.</summary>
    public void ResetInterpolation() => snapshot.Reset();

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
        if (!TryRenderScenePass(paletteRgba8, detailRings, interpAlpha, overlayInput.BlankViewport, out var swapExtent, out var compassHeading))
            return;

        var wingTint = overlayBuilder.Build(
            in overlayInput, modalSourcePixels, preModalWorldPixels, dissolveRevealMask, paletteRgba8, compassHeading);
        var isWidescreen = swapExtent.Width * 3u > swapExtent.Height * 4u + 4u;
        overlayPresenter.CompositeOverlay(overlayBuilder.OverlayRgba, wingTint, isWidescreen);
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
        bool drawWeapon)
    {
        if (!TryRenderScenePass(paletteRgba8, detailRings, interpAlpha, blankViewport, true, out _, out _))
            return;

        if (!blankViewport && overlayBuilder.BuildWeaponOnly(paletteRgba8, drawLiveOverlays, drawWeapon))
            overlayPresenter.CompositeOverlay(overlayBuilder.OverlayRgba, Vec4.Zero, false, 1f);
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

        var (vpRect, focalX, focalY) = ComputeViewport(targetExtent, fullHeight);
        var viewProj = BuildViewProjection(in camera, focalX, focalY);
        var hurtTint = ComputeHurtTint();

        var lightCount = assets.UploadPerFrameLighting(slot, paletteRgba8, camera.CamX, camera.CamZ);
        worldBuilder.Build(in camera, detailRings, interpAlpha, out var maxDrawDist);
        spriteBuilder.Build(in camera, maxDrawDist, interpAlpha);
        var skyPush = skyBuilder.Build(
            in camera, focalX, hurtTint, worldBuilder.ActiveChasmTexId, worldBuilder.ActiveChasmShadeRow);
        var worldPush = BuildWorldPushConstants(in camera, viewProj, lightCount, maxDrawDist, hurtTint, interpAlpha);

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
            WeatherSprites = new(vk, 1024),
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

    private ArenaWorldPushConstants BuildWorldPushConstants(
        in InterpolatedCameraPose camera,
        Mat4 viewProj,
        uint lightCount,
        float maxDrawDist,
        Vec4 hurtTint,
        float interpAlpha)
    {
        var isOutdoor = lightEngine.IsOutdoor;
        var isFog = lightEngine.IsFogActive;
        var isFogOverlay = lightEngine.IsFogOverlayActive;
        var isFullDay = lightEngine.IsFullDaylight;
        var lightRowLimit = isFullDay ? 0f : lightEngine.LightRowLimit;
        var darkRow = isFullDay ? 0f : lightEngine.LightRowDark;
        var fogStart = isFog ? 480f : (isFullDay ? 1e9f : maxDrawDist * 0.85f);
        var fogEnd = isFog ? 896f : (isFullDay ? 0f : maxDrawDist);
        var fogNoiseTexId = isFogOverlay ? assets.GetOrUploadFogNoiseTexture(lightEngine.GetFogNoiseMap()) : 0u;
        var packedCountAndNoise = (lightCount & 0xFFu) | ((fogNoiseTexId & 0x1FFFu) << 8);
        var scrollX = ((uint)MathF.Floor((lightEngine.FogScrollX + 4f * interpAlpha) * 0.5f)) & 0xFFFu;
        var scrollY = ((uint)MathF.Floor((lightEngine.FogScrollY + 4f * interpAlpha) * 0.5f)) & 0xFFFu;
        var packedFogFillAndScroll = (lightEngine.FogFillColor & 0xFFu) | (scrollX << 8) | (scrollY << 20);
        var outdoorFlags = (isOutdoor ? 1u : 0u) | (isFog ? 2u : 0u) | (isFogOverlay ? 4u : 0u);
        return new()
        {
            ViewProj = viewProj,
            CamPosAndMaxDist = (camera.CamX, camera.EyeUp, camera.CamZ, fogEnd),
            LightParams = (lightRowLimit, lightEngine.BehindWallPenalty, darkRow, fogStart),
            RenderFlags = (packedCountAndNoise, packedFogFillAndScroll, isFullDay ? 1u : 0u, outdoorFlags),
            HurtTint = hurtTint,
        };
    }

    private Vec4 ComputeHurtTint() =>
        skyRenderer.IsHurtShakeActive && skyRenderer.HurtDisplayMode == LevelSkyConstants.HurtModeCrossHatch
            ? new(0.85f, 0.08f, 0.05f, 0.28f)
            : Vec4.Zero;

    private static (Box2 VpRect, float FocalX, float FocalY) ComputeViewport(VkExtent2D extent, bool fullHeight)
    {
        var w = (float)Math.Max(1u, extent.Width);
        var h = (float)Math.Max(1u, extent.Height);
        var aspect = w / h;
        var targetAspect = AppVulkanPresenter.ClassicDisplayAspect;

        if (fullHeight)
        {
            var focalX = aspect >= targetAspect ? targetAspect / aspect : 1f;
            return (new(Vec2.Zero, (w, h)), focalX, BaseFocalY * HudHeightFraction);
        }

        if (aspect >= targetAspect)
        {
            var vpH = h * HudHeightFraction;
            var focalX = targetAspect / aspect;
            return (new(Vec2.Zero, (w, vpH)), focalX, BaseFocalY);
        }

        var contentH = w / targetAspect;
        var topY = (h - contentH) * 0.5f;
        var vpHeight = contentH * HudHeightFraction;
        return (new((0f, topY), (w, topY + vpHeight)), 1f, BaseFocalY);
    }

    private static Mat4 BuildViewProjection(in InterpolatedCameraPose cam, float focalX, float focalY)
    {
        var s = MathF.Sin(cam.HeadingRad);
        var c = MathF.Cos(cam.HeadingRad);
        var a = FarPlane / (FarPlane - NearPlane);
        var b = -(FarPlane * NearPlane) / (FarPlane - NearPlane);
        var dotR = cam.CamX * c - cam.CamZ * s;
        var dotF = cam.CamX * s + cam.CamZ * c;

        var pitch = cam.PitchShear;
        var row0 = new Vec4(focalX * c, 0f, -focalX * s, -focalX * dotR);
        var row1 = new Vec4(-pitch * s, focalY, -pitch * c, -focalY * cam.EyeUp + pitch * dotF);
        var row2 = new Vec4(a * s, 0f, a * c, -a * dotF + b);
        var row3 = new Vec4(s, 0f, c, -dotF);
        return Mat4.CreateRows(row0, row1, row2, row3);
    }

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
