namespace ArenaRE;

/// <summary>Handles deferred sprite click presentation, riddle opening, town welcome notices, and shaken cursor blits.</summary>
[Level]
public class LevelPlayFramePresenter(
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper,
    LevelPlayMessageBoxController messageBox,
    LevelPlayAudioController audioController,
    LevelPlayTickActionCoordinator tickActions)
{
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

    /// <summary>Resolves a deferred sprite click from the previous tick; returns true if the tick ended early.</summary>
    public bool TryPresentDeferredActorClick(
        Vec2i deferredActorClick,
        Vec2i prePhysicsTile,
        int tickStartHudDirtySerial,
        bool suppressViewportCursor)
    {
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;
        var render = renderHelper.RenderHub;
        framebuffer.Pixels.CopyTo(bufs.ModalDissolveFromPixels);

        ref var df = ref runtime.Modal.DissolveFlags;
        df.ModalHasPreSavedVram = true;
        df.ModalDrawHudOnDismiss = false;
        df.ModalPresentShakenOnDismiss = true;

        render.HudRenderer.RenderHud(
            bufs.DrawPage,
            deferredActorClick,
            true,
            render.Input.ActiveCursorRegion,
            HudRenderOptions.OverlaysAtTileNoPartyFacesOrEffectMessage(prePhysicsTile));
        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, 0);
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;

        sim.Motor.Messages.StepPreClickTimers(prePhysicsTile);

        if (tickActions.HandleDeferredActorOrObjectClick(deferredActorClick))
        {
            sim.Motor.Messages.StepEffectMessageTimer();
            CompleteHandledDeferredActorClick(framebuffer, bufs);
            return true;
        }

        render.HudRenderer.DrawEffectMessage(bufs.DrawPage, prePhysicsTile);
        sim.Motor.Messages.StepEffectMessageTimer();

        var lowHpInterfaceRedraw = sim.Combat.LowHpRedrawSerial != runtime.Core.Timing.LastLowHpRedrawSerial;
        runtime.Core.Timing.LastLowHpRedrawSerial = sim.Combat.LowHpRedrawSerial;
        var hudInterfaceRedraw = lowHpInterfaceRedraw || session.Player.Hud.HudPortraitDirtySerial != tickStartHudDirtySerial;

        df.ModalHasPreSavedVram = false;
        df.ModalPresentShakenOnDismiss = false;
        var deferredShake = renderHelper.ResolvePresentViewShake();

        if (hudInterfaceRedraw)
            RedrawHudInterface(framebuffer, bufs.DrawPage, lowHpInterfaceRedraw, deferredShake);

        render.HudRenderer.DrawPartyFaces(bufs.DrawPage);
        LevelPlayWorldLookup.ClearRow146(bufs.DrawPage);
        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, deferredShake);
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        DrawNormalFrameCursor(framebuffer, bufs, deferredShake, suppressViewportCursor, lowHpInterfaceRedraw, hudInterfaceRedraw);
        return false;
    }

    /// <summary>Presents a normal gameplay frame, handling riddles, HUD redraws, town welcome boxes, and software cursors.</summary>
    public bool TryPresentNormalFrame(
        Vec2i prePhysicsTile,
        int tickStartHudDirtySerial,
        bool suppressViewportCursor,
        bool preMenuOverlaysDrawn)
    {
        var render = renderHelper.RenderHub;
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;

        if (TryOpenPendingRiddle(framebuffer, bufs, prePhysicsTile))
            return true;

        var willOpenLevelUp = sim.ClockAndRest.HasPendingLevelUp;

        if (preMenuOverlaysDrawn)
            render.HudRenderer.DrawPostMenuOverlays(bufs.DrawPage, prePhysicsTile, !willOpenLevelUp);
        else
        {
            render.HudRenderer.RenderHud(
                bufs.DrawPage,
                render.Input.CursorPosition,
                true,
                render.Input.ActiveCursorRegion,
                willOpenLevelUp
                    ? HudRenderOptions.OverlaysAtTileNoEffectMessage(prePhysicsTile)
                    : HudRenderOptions.OverlaysAtTile(prePhysicsTile));
        }

        var willOpenTownWelcome = IsTownWelcomePending();
        var lowHpInterfaceRedraw = sim.Combat.LowHpRedrawSerial != runtime.Core.Timing.LastLowHpRedrawSerial;
        runtime.Core.Timing.LastLowHpRedrawSerial = sim.Combat.LowHpRedrawSerial;
        var hudInterfaceRedraw = lowHpInterfaceRedraw || session.Player.Hud.HudPortraitDirtySerial != tickStartHudDirtySerial;

        var rowStart = (LevelClassicHudRenderer.HudTopY - 1) * ClassicFramebuffer.Width;
        bufs.DrawPage.Pixels.Slice(rowStart, ClassicFramebuffer.Width).CopyTo(runtime.ModalBuffers.DrawPageRow146Scratch);
        sim.Motor.Messages.StepTimers(prePhysicsTile);
        var viewShake = renderHelper.ResolvePresentViewShake();

        if (hudInterfaceRedraw && !willOpenLevelUp)
            RedrawHudInterface(framebuffer, bufs.DrawPage, lowHpInterfaceRedraw, viewShake);

        if (!willOpenTownWelcome)
            LevelPlayWorldLookup.ClearRow146(bufs.DrawPage);

        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, viewShake);
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.ModernHold.LastPrePhysicsTile = prePhysicsTile;

        if (TryOpenTownWelcomeBox())
            return true;

        DrawNormalFrameCursor(framebuffer, bufs, viewShake, suppressViewportCursor, lowHpInterfaceRedraw, hudInterfaceRedraw);
        return false;
    }

    private bool IsTownWelcomePending() =>
        sim.Grid.Meta.AreaKind != ArenaAreaKind.Wilderness
        && (session.State.Flags.GameFlags & 0x0800) != 0
        && sim.Ai.FrameCounter > 4
        && !string.IsNullOrEmpty(session.State.Flags.PendingTownWelcomeText);

    private void RedrawHudInterface(ClassicFramebuffer framebuffer, ClassicFramebuffer drawPage, bool lowHpRedraw, int viewShake)
    {
        if (lowHpRedraw)
            session.Player.Hud.HudPortraitDirty = true;

        renderHelper.RenderHub.HudRenderer.DrawHudPanelAndBars(framebuffer);
        renderHelper.RenderHub.SkyRenderer.ResetWeatherDrops();

        if (viewShake != 0)
            LevelClassic3DRenderer.PresentViewWithShake(drawPage, framebuffer, 0);
    }

    private void CompleteHandledDeferredActorClick(ClassicFramebuffer framebuffer, LevelPlayBuffers bufs)
    {
        var deferredTrans = tickActions.ConsumePendingTransition();

        if (deferredTrans.HasValue)
        {
            if (deferredTrans.Value.Kind == LevelTransitionKind.OpenShopService)
            {
                LevelPlayWorldLookup.ClearRow146(framebuffer);
                LevelPlayWorldLookup.ClearRow146(bufs.WorldHudNoCursorPixels);
                tickActions.Handoff.PendingShopEntryHoldPixels = bufs.ModalDissolveFromPixels;
            }

            tickActions.HandleLevelTransition(deferredTrans.Value);
        }

        if (!deferredTrans.HasValue || deferredTrans.Value.Kind != LevelTransitionKind.OpenShopService)
        {
            renderHelper.RenderHub.HudRenderer.DrawPartyFaces(framebuffer);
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
            bufs.DrawPage,
            render.Input.CursorPosition,
            true,
            render.Input.ActiveCursorRegion,
            HudRenderOptions.OverlaysNoCompass);
        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, viewShake);
        framebuffer.Pixels.CopyTo(bufs.ModalBackdropPixels);
        renderHelper.ModalRenderer.DrawRiddleQuestionOnly(bufs.DrawPage, pendingRiddle.Value);
        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, viewShake);
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.ModernHold.LastPrePhysicsTile = prePhysicsTile;

        ref var mc = ref runtime.Modal.ModalCursor;
        mc.PendingRiddlePrePhysicsTile = prePhysicsTile;
        mc.ActiveRiddle = pendingRiddle.Value;
        runtime.ModalBuffers.RiddleEdit.Reset(
            string.Empty,
            newMaxLength: LevelPlayModalBuffers.MaxRiddleInputLength,
            newDigitsOnly: false,
            newEscExits: true);
        renderHelper.OpenModal(ActivePlayModal.RiddlePrompt);
        audioController.DrainLevelSounds();
        return true;
    }

    private bool TryOpenTownWelcomeBox()
    {
        if (sim.Grid.Meta.AreaKind == ArenaAreaKind.Wilderness
            || (session.State.Flags.GameFlags & 0x0800) == 0
            || sim.Ai.FrameCounter <= 4)
        {
            return false;
        }

        session.State.Flags.GameFlags = (ushort)(session.State.Flags.GameFlags & ~0x0800);
        var welcomeText = session.State.Flags.PendingTownWelcomeText;
        session.State.Flags.PendingTownWelcomeText = null;

        if (string.IsNullOrEmpty(welcomeText))
            return false;

        messageBox.OpenMessageBox(
            welcomeText,
            new(
                0x60,
                LevelClassicHudRenderer.HudTopY,
                5,
                CompleteTownWelcomeDismiss,
                false,
                PlayMessageFont.Arena,
                null,
                true));
        audioController.DrainLevelSounds();
        return true;
    }

    private void CompleteTownWelcomeDismiss()
    {
        var framebuffer = renderHelper.MenuHost.Screen;
        var render = renderHelper.RenderHub;
        runtime.Core.CursorSave.ActiveClipBottom = ClassicFramebuffer.Height;
        render.HudRenderer.DrawHudPanelAndBars(framebuffer);
        render.SkyRenderer.ResetWeatherDrops();
        renderHelper.RenderHudOverlaysPreservingWeapon(
            framebuffer,
            render.Input.CursorPosition,
            true,
            render.Input.ActiveCursorRegion,
            HudRenderOptions.OverlaysOnly);
        LevelPlayWorldLookup.ClearRow146(framebuffer);
        framebuffer.Pixels.CopyTo(runtime.Buffers.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;
        FinishTickTail(advancePit: true, updateMusic: true, checkPostTick: true);
    }

    private void DrawNormalFrameCursor(
        ClassicFramebuffer framebuffer,
        LevelPlayBuffers bufs,
        int viewShake,
        bool suppressViewportCursor,
        bool lowHpInterfaceRedraw,
        bool hudInterfaceRedraw)
    {
        var render = renderHelper.RenderHub;
        var cursorPos = render.Input.CursorPosition;
        runtime.Core.CursorSave.LastTickHudErasedBarCursor = hudInterfaceRedraw;
        ref var cf = ref runtime.Core.CursorFrame;

        if (hudInterfaceRedraw)
        {
            cf.BarCursorShown = false;
        }
        else if (!suppressViewportCursor)
        {
            if (cursorPos.Y >= LevelClassicHudRenderer.HudTopY)
            {
                cf.BarCursorShown = true;
                cf.BarCursorPos = cursorPos;
            }
            else cf.BarCursorShown = false;
        }

        if (!suppressViewportCursor && cursorPos.Y < LevelClassicHudRenderer.HudTopY && viewShake != 0)
        {
            render.HudRenderer.DrawCursorOverlay(bufs.DrawPage, cursorPos, render.Input.ActiveCursorRegion);
            LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, viewShake);
            framebuffer.Pixels.CopyTo(bufs.WorldHudShakenCursorPixels);
            cf.HasShakenViewportCursorFrame = true;
            cf.LastShakenCursorPos = cursorPos;
            cf.LastShakenCursorRegion = render.Input.ActiveCursorRegion;
            return;
        }

        if (!suppressViewportCursor
            && !lowHpInterfaceRedraw
            && !(hudInterfaceRedraw && cursorPos.Y >= LevelClassicHudRenderer.HudTopY))
        {
            render.HudRenderer.DrawCursorOverlay(framebuffer, cursorPos, render.Input.ActiveCursorRegion);
        }
        else if (cf.BarCursorShown)
        {
            render.HudRenderer.DrawCursorOverlay(framebuffer, cf.BarCursorPos, -1);
        }
    }
}
