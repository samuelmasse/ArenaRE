namespace ArenaRE;

/// <summary>Restores gameplay frames, flushes deferred picker ticks, and presents cast errors when pickers close.</summary>
[Level]
public class LevelPlayPickerReturnPresenter(
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper,
    LevelPlayMessageBoxController messageBox,
    LevelPlayTickWorldStepper worldStepper)
{
    /// <summary>Restores the pre-loot world frame and viewport cursor when closing the floor Loot Window.</summary>
    public void RestorePreLootModalFrame()
    {
        if (renderHelper.MenuHost.IsModernUiActive || !runtime.Core.CursorFrame.HasRenderedWorldFrame)
            return;

        var render = renderHelper.RenderHub;
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;
        bufs.WorldHudNoCursorPixels.AsSpan().CopyTo(framebuffer.Pixels);
        LevelPlayWorldLookup.ClearRow146(framebuffer);
        ref readonly var mc = ref runtime.Modal.ModalCursor;

        if (!runtime.Core.CursorFrame.LastTickSuppressViewportCursor
            && mc.ModalOpenCursorPos.Y < LevelClassicHudRenderer.HudTopY)
        {
            render.HudRenderer.DrawCursorOverlay(framebuffer, mc.ModalOpenCursorPos, mc.ModalOpenCursorRegion);
        }

        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;
    }

    /// <summary>Flushes any deferred clock-minute and PIT tick held while a Spell or Use Item picker was open.</summary>
    public void FlushPendingPickerClockTick()
    {
        if (!runtime.Core.Selection.PendingPickerClockTick)
            return;

        runtime.Core.Selection.PendingPickerClockTick = false;
        sim.Simulation.StepDeferredClockMinuteTick();

        if (sim.ClockAndRest.IsResting)
        {
            var framebuffer = renderHelper.MenuHost.Screen;
            var lightEngine = renderHelper.RenderHub.LightEngine;
            var sky = renderHelper.RenderHub.SkyRenderer;
            lightEngine.UpdateOutdoorLight(framebuffer);

            if (lightEngine.NeedsSkyObjectRebuild)
            {
                sky.RebuildSkyObjects();
                lightEngine.AcknowledgeSkyObjectRebuild();
            }

            if (lightEngine.NeedsWaterRelight)
                lightEngine.AcknowledgeWaterRelight();

            sky.UpdateSkyColors(framebuffer);
            sky.UpdateOutdoorLight(framebuffer);
            runtime.Buffers.DrawPage.SetPaletteRgb6(framebuffer.PaletteRgb6);
        }

        session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame);
    }

    /// <summary>Presents the resumed gameplay frame after committing an item in the Use Item picker.</summary>
    public void PresentAfterUseItemPickerClose(bool openedFromHudBar)
    {
        runtime.Core.CursorFrame.BarCursorShown = false;
        PresentClosedPickerFrame(openedFromHudBar, dispatchDeferredActorClick: false, onDeferredActorClick: null);
    }

    /// <summary>Restores the HUD, flushes ticks, and presents the resumed gameplay frame after canceling a picker.</summary>
    public void FinishPickerCancelFrame(bool openedFromHudBar)
    {
        renderHelper.RenderHub.HudRenderer.DrawHudPanelAndBars(renderHelper.MenuHost.Screen);

        if (!openedFromHudBar)
            sim.Motor.Messages.StepHudMessageTimer();
        else sim.Motor.SetLevitateActive(sim.Motor.IsLevitating);

        FlushPendingPickerClockTick();
        PresentAfterUseItemPickerClose(openedFromHudBar);
        renderHelper.RenderHub.Input.ResetTransientState();
        renderHelper.RenderHub.Input.LatchHeldHotkeys(renderHelper.MenuHost.Keyboard);

        if (!renderHelper.MenuHost.IsModernUiActive && openedFromHudBar)
            renderHelper.RenderHub.Input.LatchHudPickerReturnLeftButton();
    }

    /// <summary>Commits a selected spell cast or shows its cast-error box, then completes picker return presentation.</summary>
    public void PresentAfterSpellPickerClose(int spellId, Func<Vec2i, bool>? onDeferredActorClick)
    {
        var render = renderHelper.RenderHub;
        var framebuffer = renderHelper.MenuHost.Screen;
        var openedFromHudBar = runtime.Core.Selection.PendingPickerFromHudBar;
        render.HudRenderer.DrawHudPanelAndBars(framebuffer);
        runtime.Core.CursorFrame.BarCursorShown = false;

        if (!openedFromHudBar)
            sim.Motor.Messages.StepHudMessageTimer();

        sim.Magic.BeginTargetedPlayerCast(spellId);
        var castError = sim.Magic.ConsumePendingCastErrorMessage();

        if (!string.IsNullOrEmpty(castError))
        {
            runtime.Core.LatchedInput.PendingActorClickPos = null;
            ref var df = ref runtime.Modal.DissolveFlags;
            df.ModalHasPreSavedVram = false;
            df.ModalDrawHudOnDismiss = false;
            df.ModalSuppressCursorOnDismiss = false;
            df.ModalPresentShakenOnDismiss = false;
            messageBox.OpenMessageBox(
                castError,
                PlayMessageBoxOptions.CastError(() => CompleteAfterSpellPickerClose(openedFromHudBar, null)));
            return;
        }

        CompleteAfterSpellPickerClose(openedFromHudBar, onDeferredActorClick);
    }

    /// <summary>Displays the blocking once-per-day charm refusal box before finalizing Use Item picker return.</summary>
    public void PresentCharmAlreadyUsedBox(bool openedFromHudBar)
    {
        runtime.Core.CursorFrame.BarCursorShown = false;
        var msg = renderHelper.Content.Catalog.Tables.Domains.LevelSim.RestAndVision.MagicMessages.CharmUsed;
        ref var df = ref runtime.Modal.DissolveFlags;
        df.ModalHasPreSavedVram = false;
        df.ModalDrawHudOnDismiss = false;
        df.ModalSuppressCursorOnDismiss = false;
        df.ModalPresentShakenOnDismiss = false;
        messageBox.OpenMessageBox(
            msg,
            PlayMessageBoxOptions.CastError(() => CompleteAfterUseItemPickerClose(openedFromHudBar)));
    }

    private void CompleteAfterUseItemPickerClose(bool openedFromHudBar)
    {
        if (openedFromHudBar)
        {
            runtime.Core.Selection.PendingPickerFromHudBar = false;
            sim.Motor.SetLevitateActive(sim.Motor.IsLevitating);
        }

        FlushPendingPickerClockTick();
        PresentAfterUseItemPickerClose(openedFromHudBar);

        if (openedFromHudBar && !renderHelper.MenuHost.IsModernUiActive)
            renderHelper.RenderHub.Input.LatchHudPickerReturnLeftButton();
    }

    private void CompleteAfterSpellPickerClose(bool openedFromHudBar, Func<Vec2i, bool>? onDeferredActorClick)
    {
        if (openedFromHudBar)
        {
            runtime.Core.Selection.PendingPickerFromHudBar = false;
            sim.Motor.SetLevitateActive(sim.Motor.IsLevitating);
        }

        FlushPendingPickerClockTick();
        PresentClosedPickerFrame(openedFromHudBar, dispatchDeferredActorClick: true, onDeferredActorClick);

        if (openedFromHudBar && !renderHelper.MenuHost.IsModernUiActive)
            renderHelper.RenderHub.Input.LatchHudPickerReturnLeftButton();
    }

    private void PresentClosedPickerFrame(
        bool openedFromHudBar,
        bool dispatchDeferredActorClick,
        Func<Vec2i, bool>? onDeferredActorClick)
    {
        var render = renderHelper.RenderHub;
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;
        var camTile = new Vec2i(sim.Motor.CameraPosition.X >> 7, sim.Motor.CameraPosition.Y >> 7);

        if (openedFromHudBar)
        {
            worldStepper.StepWeaponAnimationFrame();
            render.HudRenderer.DrawFirstPersonOverlay(bufs.DrawPage);
            render.HudRenderer.DrawHudMessage(bufs.DrawPage);
        }

        render.HudRenderer.DrawPostMenuOverlays(bufs.DrawPage, camTile, true, !sim.ClockAndRest.IsResting);

        if (openedFromHudBar)
            sim.Motor.Messages.StepTimers(camTile);
        else sim.Motor.Messages.StepLevelAndEffectTimers(camTile);

        if (dispatchDeferredActorClick
            && !renderHelper.MenuHost.IsModernUiActive
            && runtime.Core.LatchedInput.PendingActorClickPos is { } deferredClick)
        {
            runtime.Core.LatchedInput.PendingActorClickPos = null;
            onDeferredActorClick?.Invoke(deferredClick);
        }

        var viewShake = renderHelper.ResolvePresentViewShake();
        TryRedrawDirtyHudInterface(framebuffer, bufs.DrawPage, viewShake);
        LevelPlayWorldLookup.ClearRow146(bufs.DrawPage);
        ref readonly var mc = ref runtime.Modal.ModalCursor;

        if (!runtime.Core.CursorFrame.LastTickSuppressViewportCursor
            && mc.ModalOpenCursorPos.Y < LevelClassicHudRenderer.HudTopY)
        {
            render.HudRenderer.DrawCursorOverlay(bufs.DrawPage, mc.ModalOpenCursorPos, mc.ModalOpenCursorRegion);
        }

        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, viewShake);
        render.ModernRenderer?.CommitPresentedSnapshot();
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;
    }

    private void TryRedrawDirtyHudInterface(ClassicFramebuffer framebuffer, ClassicFramebuffer drawPage, int viewShake)
    {
        var lowHpInterfaceRedraw = sim.Combat.LowHpRedrawSerial != runtime.Core.Timing.LastLowHpRedrawSerial;
        runtime.Core.Timing.LastLowHpRedrawSerial = sim.Combat.LowHpRedrawSerial;
        var hudInterfaceRedraw = lowHpInterfaceRedraw
            || session.Player.Hud.HudPortraitDirtySerial != runtime.Core.Timing.LastTickStartHudDirtySerial;

        if (!hudInterfaceRedraw)
            return;

        var render = renderHelper.RenderHub;
        runtime.Core.CursorSave.ActiveClipBottom = ClassicFramebuffer.Height;
        render.HudRenderer.FreezePortraitRecovery = false;
        render.HudRenderer.DrawHudPanelAndBars(framebuffer);
        render.HudRenderer.FreezePortraitRecovery = sim.ClockAndRest.IsResting;
        render.SkyRenderer.ResetWeatherDrops();

        if (viewShake != 0)
            LevelClassic3DRenderer.PresentViewWithShake(drawPage, framebuffer, 0);
    }
}
