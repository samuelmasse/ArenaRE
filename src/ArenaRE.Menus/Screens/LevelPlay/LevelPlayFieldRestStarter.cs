namespace ArenaRE;

/// <summary>Starts real-time field camping, presents initial rest or ambush frames, and flushes camp exit ticks.</summary>
[Level]
public class LevelPlayFieldRestStarter(
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper,
    LevelPlayMessageBoxController messageBox)
{
    /// <summary>Begins real-time field camping for <paramref name="maxHours"/> and presents frame 0 or an initial ambush.</summary>
    public void StartRealTimeFieldRest(int maxHours, bool isCountdown)
    {
        var openedFromHudBar = runtime.Core.Selection.PendingCampFromHudBar;
        runtime.Core.Selection.PendingCampFromHudBar = false;
        var dirtyBefore = session.Player.Hud.HudPortraitDirtySerial;
        sim.Ai.ClearAllActorsForRest();
        sim.ClockAndRest.StartFieldRest(maxHours, isCountdown);
        renderHelper.RenderHub.HudRenderer.FreezePortraitRecovery = true;
        runtime.Modal.RestState.ActiveFieldRestInterruptRequested = false;
        runtime.Core.CursorFrame.BarCursorShown = false;
        runtime.Core.CursorSave.LastTickStatusBarsOverBarCursor = false;
        runtime.Core.Selection.Modal = ActivePlayModal.None;
        runtime.Core.Timing.FrameAccumulatorSeconds = 0.0;

        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;
        bufs.WorldHudNoCursorPixels.AsSpan().CopyTo(bufs.ModalDissolveFromPixels);
        var bannerHoursBefore = sim.ClockAndRest.ActiveRestHours;
        var ambushText = StepInitialFieldRestSlices(isCountdown, openedFromHudBar);

        if (openedFromHudBar)
            sim.Motor.SetLevitateActive(sim.Motor.IsLevitating);

        SyncInitialRestSkyPalette(framebuffer, bufs.DrawPage);
        bufs.WorldHudNoCursorPixels.AsSpan().CopyTo(framebuffer.Pixels);

        if (!string.IsNullOrEmpty(ambushText))
        {
            PresentInitialFieldRestAmbush(framebuffer, bufs, isCountdown, openedFromHudBar, bannerHoursBefore, ambushText);
            return;
        }

        PresentInitialFieldRestFrame(framebuffer, bufs, isCountdown, openedFromHudBar, dirtyBefore);
    }

    /// <summary>Steps message timers and flushes any pending PIT tick when exiting camp without field rest.</summary>
    public void FlushNonFieldRestCampExit() => FlushNonFieldRestCampExit(true);

    /// <summary>Steps message timers and flushes any pending PIT tick, optionally redrawing live 3D exit overlays.</summary>
    public void FlushNonFieldRestCampExit(bool drawExitOverlays)
    {
        if (drawExitOverlays && !renderHelper.MenuHost.IsModernUiActive
            && !runtime.Core.ModernHold.HoldBlankViewportWithOverlaysUntilNextTick)
        {
            var framebuffer = renderHelper.MenuHost.Screen;
            var render = renderHelper.RenderHub;

            if (runtime.Core.CursorFrame.HasRenderedWorldFrame)
                runtime.Buffers.WorldHudNoCursorPixels.AsSpan().CopyTo(framebuffer.Pixels);

            renderHelper.RenderHudOverlaysPreservingWeapon(
                framebuffer, render.Input.CursorPosition, true, -1, HudRenderOptions.OverlaysOnly);
            LevelPlayWorldLookup.ClearRow146(framebuffer);
            framebuffer.Pixels.CopyTo(runtime.Buffers.WorldHudNoCursorPixels);
            runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;
        }

        sim.Motor.Messages.StepTimers(new(sim.Motor.CameraPosition.X >> 7, sim.Motor.CameraPosition.Y >> 7));
        FlushPendingCampPitTick();
    }

    private string? StepInitialFieldRestSlices(bool isCountdown, bool openedFromHudBar)
    {
        string? ambushText = null;

        void HandleCampEncounter(RolledEncounterInfo enc)
        {
            sim.Ai.StartQuestEncounter(enc.Count, enc.CreatureType, enc.Level);

            if (enc.IsQuestAmbush)
                ambushText = LevelQuestAmbushText.ExpandAndWrap(session.Content, session, in enc);
        }

        if (!isCountdown)
            sim.ClockAndRest.StepCamp20MinSlice(isCountdownMode: false, onEncounterTriggered: HandleCampEncounter);

        if (openedFromHudBar && sim.ClockAndRest.IsResting && !sim.ClockAndRest.HasHostileEnemiesNearby())
            sim.ClockAndRest.StepCamp20MinSlice(isCountdownMode: isCountdown, onEncounterTriggered: HandleCampEncounter);

        return ambushText;
    }

    private void PresentInitialFieldRestFrame(
        ClassicFramebuffer framebuffer,
        LevelPlayBuffers bufs,
        bool isCountdown,
        bool openedFromHudBar,
        int dirtyBefore)
    {
        var lowHpRedraw = session.Player.Vitals.Hp <= session.Player.Vitals.MaxHp / 10;

        if (session.Player.Hud.HudPortraitDirty || session.Player.Hud.HudPortraitDirtySerial != dirtyBefore || lowHpRedraw)
        {
            runtime.Core.CursorSave.ActiveClipBottom = ClassicFramebuffer.Height;
            renderHelper.RenderHub.HudRenderer.DrawHudPanelAndBars(framebuffer);
            renderHelper.RenderHub.SkyRenderer.ResetWeatherDrops();
        }

        ref readonly var mc = ref runtime.Modal.ModalCursor;

        if (mc.CampRestOpenCursorPos.Y < LevelClassicHudRenderer.HudTopY)
            renderHelper.RenderHub.HudRenderer.DrawCursorOverlay(bufs.DrawPage, mc.CampRestOpenCursorPos, mc.CampRestOpenCursorRegion);

        var startBanner = sim.ClockAndRest.FormatActiveRestBanner(isCountdown, sim.ClockAndRest.ActiveRestHours);
        runtime.Modal.RestState.ActiveRestBannerText = startBanner;
        var camTile = new Vec2i(sim.Motor.CameraPosition.X >> 7, sim.Motor.CameraPosition.Y >> 7);
        DrawInitialFieldRestOverlays(bufs.DrawPage, openedFromHudBar, startBanner, camTile);
        sim.Motor.Messages.StepTimers(camTile);
        LevelPlayWorldLookup.ClearRow146(bufs.DrawPage);
        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, renderHelper.ResolvePresentViewShake());
        renderHelper.RenderHub.ModernRenderer?.CommitPresentedSnapshot();

        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;
        runtime.Core.CursorFrame.BarCursorShown = false;
        runtime.Core.CursorSave.LastTickStatusBarsOverBarCursor = false;
        sim.Simulation.StepDeferredClockMinuteTick();
        FlushPendingCampPitTick();
    }

    private void DrawInitialFieldRestOverlays(
        ClassicFramebuffer drawPage,
        bool openedFromHudBar,
        string startBanner,
        Vec2i camTile)
    {
        var hud = renderHelper.RenderHub.HudRenderer;

        if (openedFromHudBar)
        {
            if (sim.Motor.IsWeaponDrawn)
                hud.DrawFirstPersonWeaponReadOnly(drawPage);

            hud.DrawHeldKeys(drawPage);
            hud.DrawPartyFaces(drawPage);
            hud.DrawRestBanner(drawPage, startBanner);
            hud.DrawLevelText(drawPage);
            hud.DrawHudMessage(drawPage);
            hud.DrawEffectMessage(drawPage, camTile);
        }
        else
        {
            hud.DrawHeldKeys(drawPage);
            hud.DrawPartyFaces(drawPage);
            hud.DrawHudMessage(drawPage);
            hud.DrawEffectMessage(drawPage, camTile);
            hud.DrawRestBanner(drawPage, startBanner);
        }
    }

    private void PresentInitialFieldRestAmbush(
        ClassicFramebuffer framebuffer,
        LevelPlayBuffers bufs,
        bool isCountdown,
        bool openedFromHudBar,
        int bannerHours,
        string ambushText)
    {
        ref readonly var mc = ref runtime.Modal.ModalCursor;

        if (mc.CampRestOpenCursorPos.Y < LevelClassicHudRenderer.HudTopY)
            renderHelper.RenderHub.HudRenderer.DrawCursorOverlay(bufs.DrawPage, mc.CampRestOpenCursorPos, mc.CampRestOpenCursorRegion);

        var startBanner = sim.ClockAndRest.FormatActiveRestBanner(isCountdown, bannerHours);
        runtime.Modal.RestState.ActiveRestBannerText = startBanner;
        var hud = renderHelper.RenderHub.HudRenderer;

        if (openedFromHudBar)
        {
            if (sim.Motor.IsWeaponDrawn)
                hud.DrawFirstPersonWeaponReadOnly(bufs.DrawPage);

            hud.DrawHeldKeys(bufs.DrawPage);
            hud.DrawPartyFaces(bufs.DrawPage);
            hud.DrawRestBanner(bufs.DrawPage, startBanner);
            hud.DrawLevelText(bufs.DrawPage);
            hud.DrawHudMessage(bufs.DrawPage);
        }
        else
        {
            hud.DrawHeldKeys(bufs.DrawPage);
            hud.DrawPartyFaces(bufs.DrawPage);
            hud.DrawHudMessage(bufs.DrawPage);
            hud.DrawRestBanner(bufs.DrawPage, startBanner);
        }

        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, renderHelper.ResolvePresentViewShake());
        renderHelper.RenderHub.ModernRenderer?.CommitPresentedSnapshot();
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;

        ref var df = ref runtime.Modal.DissolveFlags;
        df.ModalHasPreSavedVram = true;
        df.ModalDrawHudOnDismiss = true;
        messageBox.OpenMessageBox(
            ambushText,
            new(
                QuestRules.DefaultQuestTextColor,
                LevelClassicHudRenderer.HudTopY,
                5,
                CompleteFieldRestAmbushDismiss,
                true,
                PlayMessageFont.Arena,
                null,
                false));
    }

    private void CompleteFieldRestAmbushDismiss()
    {
        sim.ClockAndRest.CancelRestKeepSubStep();
        renderHelper.RenderHub.HudRenderer.FreezePortraitRecovery = false;
        session.Player.Hud.HudPortraitDirty = true;
        runtime.Core.CursorSave.ActiveClipBottom = ClassicFramebuffer.Height;
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;
        runtime.Modal.RestState.ActiveRestBannerText = null;
        FlushPendingCampPitTick();
    }

    private void SyncInitialRestSkyPalette(ClassicFramebuffer framebuffer, ClassicFramebuffer drawPage)
    {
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
        drawPage.SetPaletteRgb6(framebuffer.PaletteRgb6);
    }

    private void FlushPendingCampPitTick()
    {
        if (!runtime.Core.Selection.PendingCampPitTick)
            return;

        runtime.Core.Selection.PendingCampPitTick = false;
        session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame);
    }
}
