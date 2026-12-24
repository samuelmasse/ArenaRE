namespace ArenaRE;

/// <summary>Owns gameplay split-DAC uploads, fades, modal open state, HUD overlay helpers, and frame dispatch.</summary>
[Level]
public class LevelPlayRenderHelper(
    AppArenaContent content,
    AppMenuHost menuHost,
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayRenderHub render,
    LevelPlayModalRenderer modalRenderer,
    LevelPlayRuntime runtime,
    LevelPlayMainFrameRenderer mainFrameRenderer)
{
    /// <summary>Gets the unpacked executable catalog content service.</summary>
    public AppArenaContent Content => content;

    /// <summary>Gets the shared classic menu host and framebuffer owner.</summary>
    public AppMenuHost MenuHost => menuHost;

    /// <summary>Gets the active world session bound to this level.</summary>
    public WorldSession Session => session;

    /// <summary>Gets the level render, lighting, sky, and input hub.</summary>
    public LevelPlayRenderHub RenderHub => render;

    /// <summary>Gets the gameplay modal overlay renderer.</summary>
    public LevelPlayModalRenderer ModalRenderer => modalRenderer;

    /// <summary>Advances the classic HUD status-message countdown timer by one tick.</summary>
    public void StepHudMessageTimer() => sim.Motor.Messages.StepHudMessageTimer();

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
    public void StartSplitPaletteUpload(bool clearFullScreen) => StartSplitPaletteUpload(clearFullScreen, false, null);

    /// <summary>Begins the 3-retrace split-DAC VGA palette upload with an optional completion callback.</summary>
    public void StartSplitPaletteUpload(bool clearFullScreen, bool preserveExistingHud, Action? onUploadComplete)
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

        if (preserveExistingHud)
            framebuffer.Pixels[..(LevelClassicHudRenderer.HudTopY * ClassicFramebuffer.Width)].Clear();
        else
        {
            framebuffer.Clear(0);

            if (!clearFullScreen)
                render.HudRenderer.DrawHudPanelAndBars(framebuffer);
        }

        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.LoadFlags.HasPreviewOnlyFrame = false;

        Action finishUpload = () => FinishSplitPaletteUpload(framebuffer, bufs, preserveExistingHud, onUploadComplete);

        if (sim.Grid.Meta.AreaKind == ArenaAreaKind.Wilderness && !clearFullScreen)
        {
            runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;
            bufs.Fade.StartFadeIn(
                steps: 1,
                retracesPerStep: ClassicPaletteFade.FastFadeRetraces,
                onComplete: () => bufs.Fade.StartFullHold(ClassicPaletteFade.FastFadeRetraces, onComplete: finishUpload));
            return;
        }

        bufs.Fade.StartFadeIn(steps: 1, retracesPerStep: ClassicPaletteFade.FastFadeRetraces, onComplete: finishUpload);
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

    /// <summary>Computes the classic audio detail percentage from the Options detail ring count.</summary>
    public int ComputeAudioDetailLevelPercent() =>
        Math.Clamp((render.Renderer3D.PendingDetailRings - LevelClassic3DRenderer.MinDetailRings) * 5, 10, 100);

    /// <summary>Captures cursor region, clears transient input, and begins a classic palette fade-out.</summary>
    public void FadeTo(Action transition, int steps, int leadHoldRetraces)
    {
        runtime.Core.CursorSave.SavedFadeCursorRegion = render.Input.ActiveCursorRegion;
        runtime.Core.CursorSave.SavedFadeCursorPos = render.Input.CursorPosition;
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
        session.State.Flags.PendingUnconsumedKeyInBuffer = false;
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
    public PlayModalRenderContext BuildModalRenderContext(bool drawCursor) =>
        mainFrameRenderer.BuildModalRenderContext(drawCursor);

    /// <summary>Builds the optional inline-edit and message-box context from current runtime state.</summary>
    public PlayModalEditContext BuildModalEditContext() => mainFrameRenderer.BuildModalEditContext();

    /// <summary>Presents the active dissolve, gameplay modal, or live 3D + HUD + software cursor frame.</summary>
    public void RenderMainFrame() => mainFrameRenderer.RenderMainFrame();

    private void FinishSplitPaletteUpload(
        ClassicFramebuffer framebuffer,
        LevelPlayBuffers bufs,
        bool preserveExistingHud,
        Action? onUploadComplete)
    {
        if (preserveExistingHud)
            session.Player.Hud.HudPortraitDirty = true;

        framebuffer.SetPaletteRgb6(bufs.DrawPage.PaletteRgb6);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = false;
        runtime.Core.LoadFlags.HasPreviewOnlyFrame = false;
        onUploadComplete?.Invoke();
    }
}
