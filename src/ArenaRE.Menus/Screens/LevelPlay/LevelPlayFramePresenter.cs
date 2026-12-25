namespace ArenaRE;

/// <summary>Handles deferred sprite click presentation, riddle opening, and normal gameplay frame blits.</summary>
[Level]
public class LevelPlayFramePresenter(
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper,
    LevelPlayAudioController audioController,
    LevelPlayTickActionCoordinator tickActions,
    LevelPlayFrameNoticeHandler notices,
    LevelPlayFrameCursorPresenter cursorPresenter)
{
    /// <summary>Pending flag signaling that a sensed quest creature/scene notice should be evaluated.</summary>
    public const ushort PendingFlagQuestScene = 0x0200;

    /// <summary>UI flag tracking whether the current floor's quest-sense notice has already been shown.</summary>
    public const ushort UiFlagQuestNoticeShown = 0x0400;

    /// <summary>Runs the mid-tick sound drain and area music selection step using pre-clock environment state.</summary>
    public void RunDosAreaMusicStep(int? skyTimeOverride, byte? weatherCodeOverride)
    {
        audioController.DrainLevelSounds();
        audioController.UpdateDynamicMusic(skyTimeOverride, weatherCodeOverride);
    }

    /// <summary>Drains sounds, optionally advances PIT ticks, updates music, and optionally checks post-tick events.</summary>
    public void FinishTickTail(bool advancePit, bool updateMusic, bool checkPostTick)
    {
        if (advancePit)
            session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame);

        audioController.DrainLevelSounds();

        if (updateMusic)
            audioController.UpdateDynamicMusic();

        if (checkPostTick)
            tickActions.CheckPostTickEvents();
    }

    /// <summary>Opens any pending combat surrender message box using the provided dismiss continuation.</summary>
    public bool TryOpenPendingSurrenderBox(Action onDismiss) => notices.TryOpenPendingSurrenderBox(onDismiss);

    /// <summary>Resolves a deferred sprite click from the previous tick; returns true if the tick ended early.</summary>
    public bool TryPresentDeferredActorClick(
        Vec2i deferredActorClick,
        Vec2i prePhysicsTile,
        int tickStartHudDirtySerial,
        bool suppressViewportCursor)
    {
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;
        PrepareDeferredActorClickFrame(framebuffer, bufs, deferredActorClick, prePhysicsTile);

        if (tickActions.HandleDeferredActorOrObjectClick(deferredActorClick))
        {
            sim.Motor.Messages.StepEffectMessageTimer();
            CompleteHandledDeferredActorClick(framebuffer, bufs);
            return true;
        }

        FinishUnhandledDeferredActorClick(
            framebuffer, bufs, prePhysicsTile, tickStartHudDirtySerial, suppressViewportCursor);
        return false;
    }

    /// <summary>Presents a normal gameplay frame, handling riddles, HUD redraws, notice modals, and software cursors.</summary>
    public bool TryPresentNormalFrame(
        Vec2i prePhysicsTile,
        int tickStartHudDirtySerial,
        bool suppressViewportCursor,
        bool suppressBarCursor,
        bool preMenuOverlaysDrawn)
    {
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;

        if (TryOpenPendingRiddle(framebuffer, bufs, prePhysicsTile))
            return true;

        var willOpenLevelUp = sim.ClockAndRest.HasPendingLevelUp;
        var willOpenSurrender = sim.Combat.HasPendingSurrenderMessage;
        var hasQuestSceneFlag = (session.State.Flags.PendingFlags & PendingFlagQuestScene) != 0;
        session.State.Flags.PendingFlags = (ushort)(session.State.Flags.PendingFlags & ~PendingFlagQuestScene);
        var willOpenQuestSense = notices.IsQuestSensePending(hasQuestSceneFlag);
        var willOpenHoliday = notices.TryResolvePendingHoliday(out var holidayIndex);

        RenderNormalFrameOverlays(
            bufs.DrawPage, prePhysicsTile, preMenuOverlaysDrawn, willOpenLevelUp,
            willOpenSurrender, willOpenQuestSense, willOpenHoliday);

        var willOpenTownWelcome = notices.IsTownWelcomePending();
        var lowHpInterfaceRedraw = sim.Combat.LowHpRedrawSerial != runtime.Core.Timing.LastLowHpRedrawSerial;
        runtime.Core.Timing.LastLowHpRedrawSerial = sim.Combat.LowHpRedrawSerial;
        var hudInterfaceRedraw = lowHpInterfaceRedraw || session.Player.Hud.HudPortraitDirtySerial != tickStartHudDirtySerial;
        var viewShake = PrepareAndPresentNormalFrame(
            framebuffer, bufs, prePhysicsTile, willOpenLevelUp, willOpenTownWelcome,
            willOpenQuestSense, willOpenHoliday, lowHpInterfaceRedraw, hudInterfaceRedraw);

        if (notices.TryOpenPostPresentNotice(willOpenHoliday, holidayIndex, willOpenQuestSense))
            return true;

        runtime.Modal.ModalCursor.ModalOpenCursorRegion = -1;
        cursorPresenter.DrawNormalFrameCursor(
            framebuffer, bufs, viewShake, suppressViewportCursor, suppressBarCursor,
            lowHpInterfaceRedraw, hudInterfaceRedraw && !willOpenLevelUp);
        return false;
    }

    private void PrepareDeferredActorClickFrame(
        ClassicFramebuffer framebuffer,
        LevelPlayBuffers bufs,
        Vec2i deferredActorClick,
        Vec2i prePhysicsTile)
    {
        var render = renderHelper.RenderHub;
        framebuffer.Pixels.CopyTo(bufs.ModalDissolveFromPixels);

        ref var df = ref runtime.Modal.DissolveFlags;
        df.ModalHasPreSavedVram = true;
        df.ModalDrawHudOnDismiss = false;
        df.ModalPresentShakenOnDismiss = true;

        ref var mc = ref runtime.Modal.ModalCursor;
        mc.ModalOpenCursorPos = deferredActorClick;
        mc.ModalOpenCursorRegion = render.Input.ActiveCursorRegion;

        render.HudRenderer.RenderHud(
            bufs.DrawPage,
            deferredActorClick,
            true,
            render.Input.ActiveCursorRegion,
            HudRenderOptions.OverlaysAtTileNoPartyFacesOrEffectMessage(prePhysicsTile));
        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, 0);
        render.ModernRenderer?.CommitPresentedSnapshot();
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        sim.Motor.Messages.StepPreClickTimers(prePhysicsTile);
    }

    private void FinishUnhandledDeferredActorClick(
        ClassicFramebuffer framebuffer,
        LevelPlayBuffers bufs,
        Vec2i prePhysicsTile,
        int tickStartHudDirtySerial,
        bool suppressViewportCursor)
    {
        var render = renderHelper.RenderHub;
        render.HudRenderer.DrawEffectMessage(bufs.DrawPage, prePhysicsTile);
        sim.Motor.Messages.StepEffectMessageTimer();

        var lowHpInterfaceRedraw = sim.Combat.LowHpRedrawSerial != runtime.Core.Timing.LastLowHpRedrawSerial;
        runtime.Core.Timing.LastLowHpRedrawSerial = sim.Combat.LowHpRedrawSerial;
        var hudInterfaceRedraw = lowHpInterfaceRedraw || session.Player.Hud.HudPortraitDirtySerial != tickStartHudDirtySerial;

        ref var df = ref runtime.Modal.DissolveFlags;
        df.ModalHasPreSavedVram = false;
        df.ModalPresentShakenOnDismiss = false;
        runtime.Modal.ModalCursor.ModalOpenCursorRegion = -1;
        var deferredShake = renderHelper.ResolvePresentViewShake();

        if (hudInterfaceRedraw)
            cursorPresenter.RedrawHudInterface(framebuffer, bufs.DrawPage, lowHpInterfaceRedraw, deferredShake);

        render.HudRenderer.DrawPartyFaces(bufs.DrawPage);
        LevelPlayWorldLookup.ClearRow146(bufs.DrawPage);
        render.Renderer3D.CommitPendingDetailRings();

        if (deferredShake != 0 && runtime.Core.LoadFlags.HasPreviewOnlyFrame)
            framebuffer.Pixels[..(LevelClassic3DRenderer.ViewportHeight * ClassicFramebuffer.Width)].Clear();

        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, deferredShake);
        render.ModernRenderer?.CommitPresentedSnapshot();
        runtime.Core.LoadFlags.HasPreviewOnlyFrame = false;
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        cursorPresenter.DrawNormalFrameCursor(
            framebuffer, bufs, deferredShake, suppressViewportCursor,
            suppressViewportCursor, lowHpInterfaceRedraw, hudInterfaceRedraw);
    }

    private void RenderNormalFrameOverlays(
        ClassicFramebuffer drawPage,
        Vec2i prePhysicsTile,
        bool preMenuOverlaysDrawn,
        bool willOpenLevelUp,
        bool willOpenSurrender,
        bool willOpenQuestSense,
        bool willOpenHoliday)
    {
        var render = renderHelper.RenderHub;
        var drawCompass = !sim.ClockAndRest.IsResting;

        if (preMenuOverlaysDrawn)
        {
            render.HudRenderer.DrawPostMenuOverlays(
                drawPage, prePhysicsTile, !willOpenLevelUp && !willOpenSurrender, drawCompass);
            return;
        }

        var hudOptions = willOpenSurrender || willOpenQuestSense || willOpenHoliday
            ? HudRenderOptions.OverlaysAtTileNoPartyFacesOrEffectMessage(prePhysicsTile)
            : willOpenLevelUp
                ? HudRenderOptions.OverlaysAtTileNoEffectMessage(prePhysicsTile)
                : HudRenderOptions.OverlaysAtTile(prePhysicsTile);

        if (!drawCompass)
            hudOptions = hudOptions with { DrawCompass = false };

        render.HudRenderer.RenderHud(
            drawPage, render.Input.CursorPosition, true, render.Input.ActiveCursorRegion, hudOptions);
    }

    private int PrepareAndPresentNormalFrame(
        ClassicFramebuffer framebuffer,
        LevelPlayBuffers bufs,
        Vec2i prePhysicsTile,
        bool willOpenLevelUp,
        bool willOpenTownWelcome,
        bool willOpenQuestSense,
        bool willOpenHoliday,
        bool lowHpInterfaceRedraw,
        bool hudInterfaceRedraw)
    {
        var rowStart = (LevelClassicHudRenderer.HudTopY - 1) * ClassicFramebuffer.Width;
        bufs.DrawPage.Pixels.Slice(rowStart, ClassicFramebuffer.Width).CopyTo(runtime.ModalBuffers.DrawPageRow146Scratch);
        sim.Motor.Messages.StepTimers(prePhysicsTile);
        var viewShake = renderHelper.ResolvePresentViewShake();

        if (hudInterfaceRedraw && !willOpenLevelUp)
            cursorPresenter.RedrawHudInterface(framebuffer, bufs.DrawPage, lowHpInterfaceRedraw, viewShake);

        if (!willOpenTownWelcome && !willOpenQuestSense && !willOpenHoliday)
            LevelPlayWorldLookup.ClearRow146(bufs.DrawPage);

        renderHelper.RenderHub.Renderer3D.CommitPendingDetailRings();

        var hadRenderedWorldFrame = runtime.Core.CursorFrame.HasRenderedWorldFrame
            && !runtime.Core.LoadFlags.HasPreviewOnlyFrame;
        var isFirstTickQuestDissolve = willOpenQuestSense && (!hadRenderedWorldFrame || sim.Ai.FrameCounter <= 1);

        if (isFirstTickQuestDissolve)
        {
            var hudStart = LevelClassicHudRenderer.HudTopY * ClassicFramebuffer.Width;
            bufs.ModalDissolveFromPixels.AsSpan(0, hudStart).Clear();
            runtime.ModalBuffers.PreTickVramPixels.AsSpan(hudStart).CopyTo(bufs.ModalDissolveFromPixels.AsSpan(hudStart));
        }
        else if (willOpenQuestSense || willOpenHoliday)
        {
            runtime.ModalBuffers.PreTickVramPixels.AsSpan().CopyTo(bufs.ModalDissolveFromPixels);
        }

        if (viewShake != 0 && runtime.Core.LoadFlags.HasPreviewOnlyFrame)
            framebuffer.Pixels[..(LevelClassic3DRenderer.ViewportHeight * ClassicFramebuffer.Width)].Clear();

        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, viewShake);
        renderHelper.RenderHub.ModernRenderer?.CommitPresentedSnapshot();
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.LoadFlags.HasPreviewOnlyFrame = false;
        runtime.Core.ModernHold.LastPrePhysicsTile = prePhysicsTile;
        return viewShake;
    }

    private void CompleteHandledDeferredActorClick(ClassicFramebuffer framebuffer, LevelPlayBuffers bufs)
    {
        var deferredTrans = tickActions.ConsumePendingTransition();

        if (deferredTrans.HasValue)
            tickActions.HandleLevelTransition(deferredTrans.Value);

        if (runtime.Core.Timing.IsUnloaded && !deferredTrans.HasValue)
            LevelPlayWorldLookup.ClearRow146(bufs.WorldHudNoCursorPixels);

        if ((!deferredTrans.HasValue || deferredTrans.Value.Kind != LevelTransitionKind.OpenShopService)
            && !runtime.Core.Timing.IsUnloaded
            && runtime.Core.Selection.Modal == ActivePlayModal.None
            && !renderHelper.MenuHost.Dissolve.IsActive)
        {
            renderHelper.RenderHub.HudRenderer.DrawPartyFaces(framebuffer);
            LevelPlayWorldLookup.ClearRow146(framebuffer);
            framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        }

        if (runtime.Core.Timing.IsUnloaded || bufs.Fade.IsFadingOut)
            runtime.Modal.RestState.PendingSubstatePitTick = true;
        else session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame);

        FinishTickTail(advancePit: false, updateMusic: true, checkPostTick: true);
    }

    private bool TryOpenPendingRiddle(ClassicFramebuffer framebuffer, LevelPlayBuffers bufs, Vec2i prePhysicsTile)
    {
        var pendingRiddle = sim.Doors.ConsumePendingRiddle();

        if (!pendingRiddle.HasValue)
            return false;

        var render = renderHelper.RenderHub;
        var viewShake = renderHelper.ResolvePresentViewShake();
        render.HudRenderer.RenderHud(
            bufs.DrawPage, render.Input.CursorPosition, true, render.Input.ActiveCursorRegion, HudRenderOptions.OverlaysForRiddle);
        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, viewShake);
        framebuffer.Pixels.CopyTo(bufs.ModalBackdropPixels);
        renderHelper.ModalRenderer.DrawRiddleQuestionOnly(bufs.DrawPage, pendingRiddle.Value);
        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, viewShake);
        render.ModernRenderer?.CommitPresentedSnapshot();
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.ModernHold.LastPrePhysicsTile = prePhysicsTile;

        ref var mc = ref runtime.Modal.ModalCursor;
        mc.PendingRiddlePrePhysicsTile = prePhysicsTile;
        mc.ActiveRiddle = pendingRiddle.Value;
        runtime.ModalBuffers.RiddleEdit.Reset(
            string.Empty, newMaxLength: LevelPlayModalBuffers.MaxRiddleInputLength, newDigitsOnly: false, newEscExits: false);
        runtime.ModalBuffers.RiddleEdit.SeedCarriedBlinkCounter(render.Renderer3D.LastSpriteDstHeight);
        renderHelper.OpenModal(ActivePlayModal.RiddlePrompt);
        audioController.DrainLevelSounds();
        return true;
    }
}
