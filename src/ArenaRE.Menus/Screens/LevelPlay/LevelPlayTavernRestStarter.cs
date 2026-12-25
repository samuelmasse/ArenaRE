namespace ArenaRE;

/// <summary>Executes rented tavern-room rest hours, Ria dream visions, and bedroom palette fades.</summary>
[Level]
public class LevelPlayTavernRestStarter(
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper,
    LevelPlayMessageBoxController messageBox,
    LevelPlayTransitionController transitions)
{
    /// <summary>Steps tavern-room rest hours and launches a Ria dream vision or bedroom fade-out.</summary>
    public void ExecuteTavernRoomRest(int maxHours, bool isCountdown, RestLegalityResult legality)
    {
        var restedHours = 0;

        for (var h = 0; h < maxHours; h++)
        {
            string? ambushText = null;
            var res = sim.ClockAndRest.StepRestHour(
                legality.IsTavernRoom,
                legality.RoomTier,
                legality.IsIllegalCityRest,
                h > 0,
                enc =>
                {
                    sim.Ai.StartQuestEncounter(enc.Count, enc.CreatureType, enc.Level);

                    if (enc.IsQuestAmbush)
                        ambushText = LevelQuestAmbushText.ExpandAndWrap(session.Content, session, in enc);
                });

            if (HandleTavernRestInterruption(in res, ambushText))
                return;

            restedHours += res.HoursRested;

            if (res.RoomExpired || (!isCountdown && res.IsFullyRecovered))
                break;
        }

        var dream = sim.ClockAndRest.EvaluateAndArmRiaDream();

        if (dream.Triggered)
        {
            sim.ClockAndRest.PlaceDreamSpawn();
            BeginTavernDreamVision(new(restedHours, 0, RestOutcomeFlags.None, null, dream, null), restedHours, isCountdown);
            return;
        }

        runtime.Core.Selection.Modal = ActivePlayModal.None;
        BeginTavernBedroomFade(restedHours, isCountdown);
    }

    private void BeginTavernDreamVision(RestHoursResult res, int restedHours, bool isCountdown)
    {
        runtime.Core.Selection.Modal = ActivePlayModal.None;
        runtime.Core.Selection.PendingCampPitTick = false;
        ref var rest = ref runtime.Modal.RestState;
        rest.PendingTavernRestHours = restedHours;
        rest.PendingTavernRestIsCountdown = isCountdown;

        if (renderHelper.MenuHost.IsModernUiActive)
        {
            rest.PendingTavernRestStepsRemaining = 1;
            runtime.Core.CursorSave.HasSavedSubscreenRestore = false;
            transitions.StartVisionFade(VisionRequest.FromRestDream(res), 0, ClassicPaletteFade.DefaultFadeOutSteps, 0);
            return;
        }

        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;

        if (runtime.Core.CursorFrame.HasRenderedWorldFrame)
            bufs.WorldHudNoCursorPixels.AsSpan().CopyTo(framebuffer.Pixels);

        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);

        if (res.Dream.FirstDreamTextId <= 0)
        {
            framebuffer.Pixels.CopyTo(bufs.SavedSubscreenRestorePixels);
            runtime.Core.CursorSave.HasSavedSubscreenRestore = true;
        }
        else runtime.Core.CursorSave.HasSavedSubscreenRestore = false;

        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;
        runtime.Core.CursorFrame.BarCursorShown = false;
        var openedFromHudBar = runtime.Core.Selection.PendingCampFromHudBar;
        runtime.Core.Selection.PendingCampFromHudBar = false;
        rest.PendingTavernRestStepsRemaining = openedFromHudBar ? 2 : 3;

        if (rest.PendingTavernRestStepsRemaining == 2)
            sim.Motor.Physics.SetFlag(PlayerPhysicsFlags.HasSteppedPhysics, true);

        transitions.StartVisionFade(
            VisionRequest.FromRestDream(res),
            ClassicPaletteFade.ReadPaletteLeadRetraces,
            ClassicPaletteFade.DefaultFadeOutSteps,
            ClassicPaletteFade.FastFadeRetraces);
    }

    private bool HandleTavernRestInterruption(in RestHoursResult res, string? ambushText)
    {
        if (res.InterruptedByGuard)
        {
            runtime.Core.Selection.Modal = ActivePlayModal.None;
            FlushNonFieldRestCampExit();
            sim.Ai.AlertCityGuards();
            sim.Motor.ShowMessage(string.IsNullOrEmpty(res.Message) ? "Halt! Loitering is forbidden!" : res.Message, 75);
            return true;
        }

        if (res.InterruptedByEncounter)
        {
            runtime.Core.Selection.Modal = ActivePlayModal.None;
            FlushNonFieldRestCampExit();

            if (runtime.Core.CursorFrame.HasRenderedWorldFrame)
                runtime.Buffers.WorldHudNoCursorPixels.AsSpan().CopyTo(renderHelper.MenuHost.Screen.Pixels);

            var isQuestAmbush = res.Encounter is { IsQuestAmbush: true };
            var text = (isQuestAmbush
                ? ambushText
                : (string.IsNullOrEmpty(res.Message) ? "Your rest has been interrupted!" : res.Message)) ?? string.Empty;
            var color = isQuestAmbush
                ? QuestRules.DefaultQuestTextColor
                : (byte)0x60;

            if (!renderHelper.MenuHost.IsModernUiActive)
                runtime.Core.ModernHold.SuppressLiveOverlaysDuringModal = true;

            messageBox.OpenMessageBox(
                text,
                new(color, LevelClassicHudRenderer.HudTopY, 5, CompleteTavernAmbushDismiss, isQuestAmbush, PlayMessageFont.Arena, null, false));
            return true;
        }

        if (res.InterruptedByDeath)
        {
            runtime.Core.Selection.Modal = ActivePlayModal.None;
            FlushNonFieldRestCampExit();
            sim.Motor.ShowMessage(string.IsNullOrEmpty(res.Message) ? "You succumbed during your rest." : res.Message, 70);
            return true;
        }

        return false;
    }

    private void BeginTavernBedroomFade(int restedHours, bool isCountdown)
    {
        FlushNonFieldRestCampExit();
        ref var rest = ref runtime.Modal.RestState;
        rest.PendingTavernRestHours = restedHours;
        rest.PendingTavernRestIsCountdown = isCountdown;

        if (renderHelper.MenuHost.IsModernUiActive)
        {
            sim.ClockAndRest.PlaceDreamSpawn();
            session.Player.Hud.HudPortraitDirty = true;
            runtime.Buffers.Fade.Reset();
            rest.PendingTavernRestStepsRemaining = 1;
            runtime.Core.Timing.FrameAccumulatorSeconds = LevelSimulation.SecondsPerGameFrame;
            return;
        }

        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;

        if (runtime.Core.CursorFrame.HasRenderedWorldFrame)
            bufs.WorldHudNoCursorPixels.AsSpan().CopyTo(framebuffer.Pixels);

        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;
        runtime.Core.CursorFrame.BarCursorShown = false;

        var openedFromHudBar = runtime.Core.Selection.PendingCampFromHudBar;
        runtime.Core.Selection.PendingCampFromHudBar = false;
        rest.PendingTavernRestStepsRemaining = openedFromHudBar ? 2 : 3;

        bufs.Fade.StartFadeOut(
            CompleteTavernBedroomFadeOut,
            ClassicPaletteFade.DefaultFadeOutSteps,
            ClassicPaletteFade.FastFadeRetraces);
    }

    private void CompleteTavernBedroomFadeOut()
    {
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;
        framebuffer.Clear(0);
        bufs.WorldHudNoCursorPixels.AsSpan().Clear();
        sim.ClockAndRest.PlaceDreamSpawn();

        if (runtime.Modal.RestState.PendingTavernRestStepsRemaining == 2)
            sim.Motor.Physics.SetFlag(PlayerPhysicsFlags.HasSteppedPhysics, true);

        if (renderHelper.MenuHost.Assets.WorldPalette != null)
            framebuffer.SetPalette(renderHelper.MenuHost.Assets.WorldPalette);

        bufs.Fade.StartFadeIn(
            steps: 1,
            retracesPerStep: ClassicPaletteFade.FastFadeRetraces,
            onComplete: () =>
            {
                framebuffer.SetPaletteRgb6(bufs.DrawPage.PaletteRgb6);
                framebuffer.Clear(0);
                session.Player.Hud.HudPortraitDirty = true;
                renderHelper.RenderHub.HudRenderer.DrawHudPanelAndBars(framebuffer);
                renderHelper.RenderHub.SkyRenderer.ResetWeatherDrops();
                var camTile = new Vec2i(sim.Motor.CameraPosition.X >> 7, sim.Motor.CameraPosition.Y >> 7);
                renderHelper.RenderHub.HudRenderer.DrawEffectMessage(framebuffer, camTile);
                ref readonly var mc = ref runtime.Modal.ModalCursor;

                if (mc.CampRestOpenCursorPos.Y < LevelClassicHudRenderer.HudTopY)
                {
                    renderHelper.RenderHub.HudRenderer.DrawCursorOverlay(
                        framebuffer, mc.CampRestOpenCursorPos, mc.CampRestOpenCursorRegion);
                }

                framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
                runtime.Core.CursorFrame.HasRenderedWorldFrame = true;

                if (!renderHelper.MenuHost.IsModernUiActive)
                    runtime.Core.ModernHold.HoldOpaqueVramUntilNextTick = true;
            });
    }

    private void CompleteTavernAmbushDismiss()
    {
        runtime.Core.ModernHold.SuppressLiveOverlaysDuringModal = false;
        session.Player.Hud.HudPortraitDirty = true;

        if (renderHelper.MenuHost.IsModernUiActive)
            return;

        var fb = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;
        var clearRect = new Box2i(new(0, 0), new(ClassicFramebuffer.Width, LevelClassicHudRenderer.HudTopY));
        fb.FillRect(clearRect, 0);
        bufs.DrawPage.FillRect(clearRect, 0);
        renderHelper.RenderHub.HudRenderer.DrawHudPanelAndBars(fb);
        renderHelper.RenderHudOverlaysPreservingWeapon(
            fb, renderHelper.RenderHub.Input.CursorPosition, true, -1, HudRenderOptions.OverlaysOnly);
        LevelPlayWorldLookup.ClearRow146(fb);
        ref readonly var mc = ref runtime.Modal.ModalCursor;

        if (mc.CampRestOpenCursorPos.Y < LevelClassicHudRenderer.HudTopY)
        {
            renderHelper.RenderHub.HudRenderer.DrawCursorOverlay(
                fb, mc.CampRestOpenCursorPos, mc.CampRestOpenCursorRegion);
        }

        fb.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;
        runtime.Core.ModernHold.HoldBlankViewportWithOverlaysUntilNextTick = true;
    }

    private void FlushNonFieldRestCampExit()
    {
        sim.Motor.Messages.StepTimers(new(sim.Motor.CameraPosition.X >> 7, sim.Motor.CameraPosition.Y >> 7));

        if (!runtime.Core.Selection.PendingCampPitTick)
            return;

        runtime.Core.Selection.PendingCampPitTick = false;
        session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame);
    }
}
