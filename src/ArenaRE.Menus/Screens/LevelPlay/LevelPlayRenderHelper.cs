namespace ArenaRE;

/// <summary>Owns gameplay framebuffer presentation, initial split-DAC uploads, fades, modal context assembly, and cursor helpers.</summary>
[Level]
public class LevelPlayRenderHelper(
    AppArenaContent content,
    AppMenuHost menuHost,
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayRenderHub render,
    LevelPlayModalRenderer modalRenderer,
    LevelPlayModernPresenter modernPresenter,
    LevelPlayRuntime runtime)
{
    /// <summary>Gets the unpacked executable catalog content service.</summary>
    public AppArenaContent Content => content;

    /// <summary>Gets the shared classic menu host and framebuffer owner.</summary>
    public AppMenuHost MenuHost => menuHost;

    /// <summary>Gets the level render, lighting, sky, and input hub.</summary>
    public LevelPlayRenderHub RenderHub => render;

    /// <summary>Gets the gameplay modal overlay renderer.</summary>
    public LevelPlayModalRenderer ModalRenderer => modalRenderer;

    /// <summary>Advances the classic HUD effect-message countdown timer by one tick.</summary>
    public void StepEffectMessageTimer() => sim.Motor.Messages.StepEffectMessageTimer();

    /// <summary>Computes the active vertical view shake offset from hurt shake or water bob.</summary>
    public int ResolvePresentViewShake() =>
        render.SkyRenderer.IsHurtShakeActive
            ? render.SkyRenderer.ActiveShakeOffset
            : sim.Motor.Bob.WaterBobOffset;

    /// <summary>Forces any active initial fade-in to complete immediately when restoring a checkpoint.</summary>
    public void FinishInitialFade()
    {
        var bufs = runtime.Buffers;
        bufs.Fade.Reset();
        menuHost.Screen.SetPaletteRgb6(bufs.DrawPage.PaletteRgb6);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = false;
        runtime.Core.LoadFlags.HasPreviewOnlyFrame = false;
    }

    /// <summary>Begins the 3-retrace split-DAC VGA palette upload prior to frame 0 presentation.</summary>
    public void StartSplitPaletteUpload(bool clearFullScreen) => StartSplitPaletteUpload(clearFullScreen, null);

    /// <summary>Begins the 3-retrace split-DAC VGA palette upload with an optional completion callback.</summary>
    public void StartSplitPaletteUpload(bool clearFullScreen, Action? onUploadComplete)
    {
        runtime.Core.Timing.FrameAccumulatorSeconds = 0.0;
        var framebuffer = menuHost.Screen;
        var bufs = runtime.Buffers;

        if (menuHost.IsModernUiActive)
        {
            framebuffer.SetPaletteRgb6(bufs.DrawPage.PaletteRgb6);
            bufs.Fade.Reset();
            runtime.Core.CursorFrame.HasRenderedWorldFrame = false;
            runtime.Core.LoadFlags.HasPreviewOnlyFrame = false;
            runtime.Core.CursorFrame.SuppressCursorUntilNextTick = false;
            onUploadComplete?.Invoke();
            return;
        }

        if (menuHost.Assets.WorldPalette != null)
            framebuffer.SetPalette(menuHost.Assets.WorldPalette);

        framebuffer.Clear(0);

        if (!clearFullScreen)
            render.HudRenderer.DrawHudPanelAndBars(framebuffer);

        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.LoadFlags.HasPreviewOnlyFrame = false;

        void FinishUpload()
        {
            framebuffer.SetPaletteRgb6(bufs.DrawPage.PaletteRgb6);
            runtime.Core.CursorFrame.HasRenderedWorldFrame = false;
            runtime.Core.LoadFlags.HasPreviewOnlyFrame = false;
            onUploadComplete?.Invoke();
        }

        if (sim.Grid.Meta.AreaKind == ArenaAreaKind.Wilderness && !clearFullScreen)
        {
            runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;
            bufs.Fade.StartFadeIn(
                steps: 1,
                retracesPerStep: ClassicPaletteFade.FastFadeRetraces,
                onComplete: () => bufs.Fade.StartFullHold(ClassicPaletteFade.FastFadeRetraces, onComplete: FinishUpload));
            return;
        }

        bufs.Fade.StartFadeIn(steps: 1, retracesPerStep: ClassicPaletteFade.FastFadeRetraces, onComplete: FinishUpload);
    }

    /// <summary>Marks the current framebuffer pixels as already rendered after restoring a checkpoint.</summary>
    public void AdoptCurrentFramebufferAsRendered()
    {
        var framebuffer = menuHost.Screen;
        var bufs = runtime.Buffers;
        bufs.DrawPage.SetPaletteRgb6(framebuffer.PaletteRgb6);
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.LoadFlags.HasPreviewOnlyFrame = false;
    }

    /// <summary>Restores classic weapon animation state after loading a checkpoint or area transition.</summary>
    public void RestoreWeaponState(int weaponFrame, bool swinging)
    {
        ref var timing = ref runtime.Core.Timing;
        timing.DosWeaponFrame = weaponFrame;
        timing.IsWeaponSwinging = swinging;
        timing.LastLoadedWeaponType = LevelCombatInventoryRules.ComputeWeaponClass(session.Player.Pack.Inventory);
        render.HudRenderer.ExplicitDosWeaponFrame = weaponFrame;
    }

    /// <summary>Synchronizes audio detail level from the live 3D raycaster detail ring count.</summary>
    public void SyncAudioDetailFromRings(AppAudio audio)
    {
        var pct = Math.Clamp((render.Renderer3D.DetailRings - LevelClassic3DRenderer.MinDetailRings) * 5, 10, 100);
        audio.SetDetailLevel(pct);
    }

    /// <summary>Captures cursor region, clears transient input, and begins a classic palette fade-out.</summary>
    public void FadeTo(Action transition, int steps, int leadHoldRetraces)
    {
        runtime.Core.CursorSave.SavedFadeCursorRegion = render.Input.ActiveCursorRegion;
        render.Input.ResetTransientState();
        var fade = runtime.Buffers.Fade;

        if (menuHost.IsModernUiActive)
        {
            fade.Reset();
            transition();
            return;
        }

        if (leadHoldRetraces > 0)
        {
            fade.StartFullHold(
                leadHoldRetraces,
                () => fade.StartFadeOut(transition, steps, ClassicPaletteFade.FastFadeRetraces));
            return;
        }

        fade.StartFadeOut(transition, steps, ClassicPaletteFade.FastFadeRetraces);
    }

    /// <summary>Opens a gameplay modal overlay and records the cursor pose for later restoration.</summary>
    public void OpenModal(ActivePlayModal modal)
    {
        ref var mc = ref runtime.Modal.ModalCursor;
        mc.ModalOpenCursorPos = render.Input.CursorPosition;
        mc.ModalOpenCursorRegion = render.Input.ActiveCursorRegion;

        if (modal == ActivePlayModal.CampRest)
        {
            mc.CampRestOpenCursorPos = mc.ModalOpenCursorPos;
            mc.CampRestOpenCursorRegion = mc.ModalOpenCursorRegion;
        }

        render.Input.ResetTransientState();
        ref var sel = ref runtime.Core.Selection;
        sel.Modal = modal;
        sel.ListScroll = 0;
        sel.ListSelected = 0;
    }

    /// <summary>Renders HUD overlays onto <paramref name="target"/> while suppressing any first-person weapon sprite.</summary>
    public void RenderHudOverlaysWithoutWeapon(
        ClassicFramebuffer target,
        Vec2i cursorPos,
        bool drawOverlays,
        int cursorRegion,
        HudRenderOptions options)
    {
        var prevWepFrame = render.HudRenderer.ExplicitDosWeaponFrame;
        render.HudRenderer.ExplicitDosWeaponFrame = -1;
        render.HudRenderer.RenderHud(target, cursorPos, drawOverlays, cursorRegion, options);
        render.HudRenderer.ExplicitDosWeaponFrame = prevWepFrame;
    }

    /// <summary>Renders HUD overlays onto <paramref name="target"/> while hiding unsheathed weapon sprites temporarily.</summary>
    public void RenderHudOverlaysPreservingWeapon(
        ClassicFramebuffer target,
        Vec2i cursorPos,
        bool drawOverlays,
        int cursorRegion,
        HudRenderOptions options)
    {
        var prevWepFrame = render.HudRenderer.ExplicitDosWeaponFrame;

        if (!sim.Motor.IsWeaponDrawn)
            render.HudRenderer.ExplicitDosWeaponFrame = -1;

        render.HudRenderer.RenderHud(target, cursorPos, drawOverlays, cursorRegion, options);
        render.HudRenderer.ExplicitDosWeaponFrame = prevWepFrame;
    }

    /// <summary>Builds the immutable modal render context from current runtime state.</summary>
    public PlayModalRenderContext BuildModalRenderContext(bool drawCursor)
    {
        ref readonly var sel = ref runtime.Core.Selection;
        var promptText = sel.Modal == ActivePlayModal.MainQuestPrompt
            ? runtime.Modal.StoryState.ActiveMainQuestPromptText
            : null;
        return new(
            sel.Modal,
            sel.ActiveLootIndex,
            sel.ListScroll,
            sel.ListSelected,
            render.Input.CursorPosition,
            render.Renderer3D.DetailRings,
            drawCursor,
            promptText);
    }

    /// <summary>Builds the optional inline-edit and message-box context from current runtime state.</summary>
    public PlayModalEditContext BuildModalEditContext()
    {
        var modal = runtime.Core.Selection.Modal;
        ref readonly var mc = ref runtime.Modal.ModalCursor;
        var mb = runtime.ModalBuffers;
        return new(
            mc.ActiveRiddle,
            modal == ActivePlayModal.RiddlePrompt ? mb.RiddleEdit : null,
            modal == ActivePlayModal.CampHoursPrompt ? mb.CampHoursEdit : null,
            mc.ActiveMessageBox, mc.ModalOpenCursorPos, runtime.Modal.PalaceQuestState.IsPromptActive);
    }

    /// <summary>Presents the active dissolve, gameplay modal, or live 3D + HUD + software cursor frame.</summary>
    public void RenderMainFrame()
    {
        var framebuffer = menuHost.Screen;
        var bufs = runtime.Buffers;

        if (modernPresenter.TryRender(framebuffer, bufs, RenderInitialWorldPreview, RenderModalFrame))
            return;

        if (menuHost.Dissolve.IsActive)
        {
            menuHost.Dissolve.ApplyTo(framebuffer);
            DrawClassicRenderNoticeIfActive(framebuffer);
            menuHost.Presenter.Present(framebuffer, bufs.Fade);
            return;
        }

        if (runtime.Core.Selection.Modal != ActivePlayModal.None)
        {
            RenderModalFrame(framebuffer, bufs, drawCursor: true);
            DrawClassicRenderNoticeIfActive(framebuffer);
            menuHost.Presenter.Present(framebuffer, bufs.Fade);
            return;
        }

        if (TryRenderWorldOrCachedFrame(framebuffer, bufs))
            return;

        DrawClassicRenderNoticeIfActive(framebuffer);
        DrawGameplayCursorIfVisible(framebuffer, bufs.Fade);
        menuHost.Presenter.Present(framebuffer, bufs.Fade);
    }

    private void DrawClassicRenderNoticeIfActive(ClassicFramebuffer framebuffer)
    {
        var notice = menuHost.RenderSettings.ActiveNoticeText;

        if (notice.Length > 0)
            render.HudRenderer.DrawNoticeBanner(framebuffer, notice);
    }

    private void RenderModalFrame(ClassicFramebuffer framebuffer, LevelPlayBuffers bufs, bool drawCursor)
    {
        if (runtime.Core.Selection.Modal == ActivePlayModal.MessageBox)
        {
            runtime.ModalBuffers.ModalBoxPixels.AsSpan().CopyTo(framebuffer.Pixels);
            return;
        }

        if (runtime.Core.CursorFrame.HasRenderedWorldFrame)
            bufs.WorldHudNoCursorPixels.AsSpan().CopyTo(framebuffer.Pixels);

        var ctx = BuildModalRenderContext(drawCursor);
        var edit = BuildModalEditContext();
        modalRenderer.Render(in ctx, in edit);
    }

    private bool TryRenderWorldOrCachedFrame(ClassicFramebuffer framebuffer, LevelPlayBuffers bufs)
    {
        ref var cf = ref runtime.Core.CursorFrame;

        if (!cf.HasRenderedWorldFrame)
        {
            RenderInitialWorldPreview(framebuffer, bufs);
            return false;
        }

        var fade = bufs.Fade;

        if (cf.HasShakenViewportCursorFrame
            && !(fade.IsFadingIn || fade.IsBlackHold || fade.IsFadingOut || fade.IsFullHold)
            && !cf.SuppressCursorUntilNextTick
            && !cf.LastTickSuppressViewportCursor
            && render.Input.CursorPosition == cf.LastShakenCursorPos
            && render.Input.ActiveCursorRegion == cf.LastShakenCursorRegion)
        {
            bufs.WorldHudShakenCursorPixels.AsSpan().CopyTo(framebuffer.Pixels);
            menuHost.Presenter.Present(framebuffer, fade);
            return true;
        }

        bufs.WorldHudNoCursorPixels.AsSpan().CopyTo(framebuffer.Pixels);
        return false;
    }

    private void RenderInitialWorldPreview(ClassicFramebuffer framebuffer, LevelPlayBuffers bufs)
    {
        var renderCarry = session.State.Carryover.Render;
        var savedChasmFrame = renderCarry.ChasmAnimFrame;
        var savedHurtTable = renderCarry.HurtTableKind;
        var savedHurtStep = renderCarry.HurtFlashStep;
        var savedHurtBob = renderCarry.HurtViewBobOffset;
        var savedFloorAnimState = render.Renderer3D.FloorAnimState;
        var savedRngSeed = session.Rng.Seed;
        var savedFogScrollX = render.LightEngine.FogScrollX;
        var savedFogScrollY = render.LightEngine.FogScrollY;
        var savedFogPreview = render.LightEngine.CaptureFogPreviewState();
        render.SkyRenderer.SuppressDynamicWeatherStep = true;
        render.Renderer3D.DosFrameCounter = Math.Max(0, sim.Ai.FrameCounter - 1);
        var savedDeferFog = render.Renderer3D.DeferFogOverlayToPostPhysics;
        var savedActivateFlat = render.Renderer3D.OnActivateFlatCreature;
        render.Renderer3D.DeferFogOverlayToPostPhysics = false;
        render.Renderer3D.OnActivateFlatCreature = null;
        bufs.DrawPage.SetPaletteRgb6(framebuffer.PaletteRgb6);
        bufs.DrawPage.Clear(0);
        render.ModernRenderer?.CapturePreDrawEntitySnapshots();
        render.Renderer3D.RenderWorld(bufs.DrawPage);
        render.ModernRenderer?.CapturePreTickSnapshot();
        framebuffer.SetPaletteRgb6(bufs.DrawPage.PaletteRgb6);
        render.LightEngine.RestoreFogPreviewState(in savedFogPreview);
        render.Renderer3D.OnActivateFlatCreature = savedActivateFlat;
        render.Renderer3D.DeferFogOverlayToPostPhysics = savedDeferFog;
        render.SkyRenderer.SuppressDynamicWeatherStep = false;
        render.LightEngine.FogScrollX = savedFogScrollX;
        render.LightEngine.FogScrollY = savedFogScrollY;
        session.Rng.Seed = savedRngSeed;
        renderCarry.ChasmAnimFrame = savedChasmFrame;
        renderCarry.HurtTableKind = savedHurtTable;
        renderCarry.HurtFlashStep = savedHurtStep;
        renderCarry.HurtViewBobOffset = savedHurtBob;
        render.Renderer3D.FloorAnimState = savedFloorAnimState;
        render.HudRenderer.RenderHud(
            bufs.DrawPage,
            render.Input.CursorPosition,
            !bufs.Fade.IsFadingOut,
            render.Input.ActiveCursorRegion,
            HudRenderOptions.OverlaysOnly);
        LevelPlayWorldLookup.ClearRow146(bufs.DrawPage);
        framebuffer.Pixels[..(LevelClassic3DRenderer.ViewportHeight * ClassicFramebuffer.Width)].Clear();
        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, ResolvePresentViewShake());
        render.ModernRenderer?.CommitPresentedSnapshot();
        render.HudRenderer.DrawHudPanelAndBars(framebuffer);
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.LoadFlags.HasPreviewOnlyFrame = true;
    }

    private void DrawGameplayCursorIfVisible(ClassicFramebuffer framebuffer, ClassicPaletteFade fade)
    {
        ref readonly var cf = ref runtime.Core.CursorFrame;
        ref readonly var cs = ref runtime.Core.CursorSave;

        if ((fade.IsFadingIn || fade.IsBlackHold) || cf.SuppressCursorUntilNextTick)
            return;

        if (!cf.LastTickSuppressViewportCursor && !cs.LastTickStatusBarsOverBarCursor)
        {
            if (render.Input.CursorPosition.Y < LevelClassicHudRenderer.HudTopY || !cs.LastTickHudErasedBarCursor)
            {
                var region = fade.IsFadingOut || fade.IsFullHold ? cs.SavedFadeCursorRegion : render.Input.ActiveCursorRegion;
                render.HudRenderer.DrawCursorOverlay(framebuffer, render.Input.CursorPosition, region);
            }

            return;
        }

        if (cf.BarCursorShown)
        {
            render.HudRenderer.DrawCursorOverlay(framebuffer, cf.BarCursorPos, -1);

            if (cs.LastTickStatusBarsOverBarCursor)
                render.HudRenderer.CopyStatusBarsFrom(framebuffer, runtime.Buffers.WorldHudNoCursorPixels);
        }
    }
}
