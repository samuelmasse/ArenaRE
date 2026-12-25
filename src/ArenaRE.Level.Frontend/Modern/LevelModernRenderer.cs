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

    /// <summary>Resets sub-tick interpolation history and vertical pitch after a level load or teleport.</summary>
    public void ResetInterpolation() => snapshot.Reset(true);

    /// <summary>Resets sub-tick interpolation history, optionally preserving vertical pitch on subscreen return.</summary>
    public void ResetInterpolation(bool resetPitch) => snapshot.Reset(resetPitch);

    /// <summary>Captures pre-draw flat and projectile frames before Classic world rendering advances animations.</summary>
    public void CapturePreDrawEntSnapshots() =>
        snapshot.StagePreDrawEnts(spriteBuilder.LiveFlats, spriteBuilder.SuppressLiveCreatures);

    /// <summary>Stages pre-tick camera, light, voxel, door, actor, flat, loot, and projectile state after Classic draw.</summary>
    public void CapturePreTickSnapshot()
    {
        var (chasmFrame, waterShadeRow, backdropChasmKind, ceilingPlaneHeight, floorUsedNormalLight, tempWalls, activeTempWallCount) =
            worldBuilder.CaptureRenderCarryoverAndTempWalls();
        var light = CaptureCurrentLightSnapshot(
            chasmFrame, waterShadeRow, backdropChasmKind, ceilingPlaneHeight, floorUsedNormalLight);
        snapshot.StagePreTick(
            in light, tempWalls, activeTempWallCount, worldBuilder.LiveLeakedWallShades, worldBuilder.LiveClassicSolidCaps,
            spriteBuilder.LiveFlats, spriteBuilder.LiveLoot, spriteBuilder.LiveAnimTick, spriteBuilder.SuppressLiveCreatures);
    }

    /// <summary>Commits the staged pre-tick snapshot once the matching Classic <c>DrawPage</c> is presented to the framebuffer.</summary>
    public void CommitPresentedSnapshot()
    {
        snapshot.SyncStagedFogOverlayApplied(lightEngine.IsFogOverlayAppliedOnDrawPage);
        snapshot.CommitPresented();
    }

    /// <summary>Updates the active presented lighting snapshot after deferred Classic fog is applied post-modal/fade.</summary>
    public void MarkPresentedFogOverlayApplied() => snapshot.MarkPresentedFogOverlayApplied();

    /// <summary>Renders the full-resolution widescreen Vulkan 3D scene and composites the crisp HUD/modal/cursor overlay.</summary>
    public void RenderFrame(
        in ModernOverlayFrameInput overlayInput,
        ReadOnlySpan<byte> modalSourcePixels,
        ReadOnlySpan<byte> preModalWorldPixels,
        ReadOnlySpan<byte> dissolveSourcePixels,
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
            in overlayInput, modalSourcePixels, preModalWorldPixels, dissolveSourcePixels, dissolveRevealMask, paletteRgba8,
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
        ReadOnlySpan<byte> paletteRgba8, int detailRings, float interpAlpha, bool blankViewport, bool fullHeight,
        out VkExtent2D swapExtent, out int compassHeading)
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
        var (skyPush, worldPush) = BuildScenePushConstants(
            slot, paletteRgba8, in camera, detailRings, interpAlpha, focalX, focalY);
        var uploaded = UploadVertexStreams(slot);
        var cmd = frameContext.CommandBuffer;
        var (colorView, depthView) = sceneTarget.AcquireAttachments(cmd, targetExtent, scaled);

        LevelVulkanScenePassRecorder.RecordScenePass(
            vk.Vk, in pipelines.Handles, assets.GetSceneDescriptorSet(slot), cmd,
            colorView, depthView, targetExtent, vpRect, in skyPush, in worldPush, in uploaded, blankViewport);

        if (scaled)
            sceneTarget.BlitToSwapchain(cmd, swapExtent, renderScale);
        else frameContext.MarkRendered();

        compassHeading = !renderSettings.IsModernUiActive && interpAlpha <= 0f
            ? snapshot.LiveCompassHeading
            : ((int)MathF.Round(camera.HeadingSteps)) & 0x1FF;
        return true;
    }

    private (ArenaSkyPushConstants SkyPush, ArenaWorldPushConstants WorldPush) BuildScenePushConstants(
        int slot, ReadOnlySpan<byte> paletteRgba8, in InterpolatedCameraPose camera,
        int detailRings, float interpAlpha, float focalX, float focalY)
    {
        var allowClassicClip = !renderSettings.IsModernUiActive
            && interpAlpha <= 0f
            && MathF.Abs(camera.PitchRad) <= 0.0001f
            && focalX >= 0.99f;
        var viewProj = LevelVulkanSceneMath.BuildViewProjection(in camera, focalX, focalY, allowClassicClip);
        var hurtTint = ComputeHurtTint();
        var (chasmFrame, waterShadeRow, backdropChasmKind, ceilingPlaneHeight, floorUsedNormalLight, liveTempWalls, liveTempWallCount) =
            worldBuilder.CaptureRenderCarryoverAndTempWalls();
        var light = snapshot.HasLightSnapshot
            ? snapshot.ActiveLightSnapshot
            : CaptureCurrentLightSnapshot(chasmFrame, waterShadeRow, backdropChasmKind, ceilingPlaneHeight, floorUsedNormalLight);
        var voxelPlanes = snapshot.ResolveVoxelPlanes(interpAlpha, liveTempWalls, liveTempWallCount);
        var lightCount = assets.UploadPerFrameLighting(
            slot, paletteRgba8, camera.CamX, camera.CamZ, light.Surface.ActiveLightTable,
            light.SkyWater.PlayerLightRadius, light.Fog.IsFogActive);
        var useClassicFogGrid = allowClassicClip
            && light.Fog.IsFogOverlayActive
            && light.Fog.IsFogOverlayApplied
            && lightEngine.LastFogGridQuantized.Length >= 1000;
        worldBuilder.Build(
            in camera, detailRings, interpAlpha, in light, in voxelPlanes,
            snapshot, assets.GetUploadedPointLights(slot, (int)lightCount),
            renderSettings.IsModernUiActive, allowClassicClip, out var maxDrawDist);
        spriteBuilder.Build(in camera, maxDrawDist, interpAlpha, renderSettings.IsModernUiActive, focalX >= 0.99f);
        var skyPush = skyBuilder.Build(
            in camera, focalX, focalY, hurtTint,
            worldBuilder.ActiveChasmTexId, worldBuilder.ActiveChasmShadeRow, worldBuilder.ActiveChasmSurfaceUp,
            in light, renderSettings.IsModernUiActive, useClassicFogGrid);
        var worldPush = LevelVulkanSceneMath.BuildWorldPushConstants(
            lightEngine, assets, in light, in camera, viewProj, lightCount, maxDrawDist, hurtTint, interpAlpha,
            renderSettings.IsModernUiActive, useClassicFogGrid);
        return (skyPush, worldPush);
    }

    private ModernLightSnapshot CaptureCurrentLightSnapshot(
        int chasmFrame, int waterShadeRow, byte backdropChasmKind, short ceilingPlaneHeight, bool floorUsedNormalLight)
    {
        var (isSkyFog, skyShadeRow) = skyBuilder.CaptureSkyFogState();
        return LevelVulkanSceneMath.BuildLightSnapshot(
            lightEngine, chasmFrame, waterShadeRow, backdropChasmKind, ceilingPlaneHeight, floorUsedNormalLight, isSkyFog, skyShadeRow);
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

    private UploadedSceneStreams UploadVertexStreams(int slot) => new(
        rings.WorldOpaque.Upload(slot, worldBuilder.OpaqueVertices),
        rings.WorldMasked.Upload(slot, worldBuilder.MaskedVertices),
        rings.SpriteOpaque.Upload(slot, spriteBuilder.OpaqueVertices),
        rings.SpriteTranslucent.Upload(slot, spriteBuilder.TranslucentVertices),
        rings.SkySprites.Upload(slot, skyBuilder.SkyVertices),
        rings.WeatherSprites.Upload(slot, skyBuilder.WeatherVertices));

    private Vec4 ComputeHurtTint() =>
        skyRenderer.IsHurtShakeActive && skyRenderer.HurtDisplayMode == LevelSkyConstants.HurtModeCrossHatch
            ? new(0.85f, 0.08f, 0.05f, 0.28f)
            : Vec4.Zero;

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
}
