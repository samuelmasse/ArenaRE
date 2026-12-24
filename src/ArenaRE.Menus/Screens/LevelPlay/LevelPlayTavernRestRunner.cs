namespace ArenaRE;

/// <summary>Steps post-fade tavern bedroom rest ticks and opens the tavern wake-up message box.</summary>
[Level]
public class LevelPlayTavernRestRunner(
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper,
    LevelPlayMessageBoxController messageBox,
    LevelPlayAudioController audioController)
{
    /// <summary>Steps one of the three bedroom ticks following a tavern rest fade before opening the wake-up modal.</summary>
    public void StepPendingTavernRestTick()
    {
        ref var rest = ref runtime.Modal.RestState;
        rest.PendingTavernRestStepsRemaining--;

        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;
        PresentTavernRestBedroomFrame(framebuffer, bufs, rest.PendingTavernRestStepsRemaining > 0);

        if (rest.PendingTavernRestStepsRemaining > 0)
        {
            var input = renderHelper.RenderHub.Input;
            renderHelper.RenderHub.HudRenderer.DrawCursorOverlay(framebuffer, input.CursorPosition, input.ActiveCursorRegion);
            sim.Simulation.StepDeferredClockMinuteTick();
            session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame);
            DrainAndUpdateAudio();
            return;
        }

        OpenTavernRestWakeModal(framebuffer);
    }

    private void PresentTavernRestBedroomFrame(ClassicFramebuffer framebuffer, LevelPlayBuffers bufs, bool drawPreWakeOverlays)
    {
        if (drawPreWakeOverlays && sim.Motor.IsWeaponDrawn)
            renderHelper.RenderHub.HudRenderer.DrawFirstPersonWeaponReadOnly(bufs.DrawPage);

        renderHelper.RenderHub.HudRenderer.DrawHeldKeys(bufs.DrawPage);
        renderHelper.RenderHub.HudRenderer.DrawPartyFaces(bufs.DrawPage);
        var camTile = new Vec2i(sim.Motor.CameraPosition.X >> 7, sim.Motor.CameraPosition.Y >> 7);

        if (drawPreWakeOverlays)
            renderHelper.RenderHub.HudRenderer.DrawEffectMessage(bufs.DrawPage, camTile);

        sim.Motor.Messages.StepEffectMessageTimer();
        LevelPlayWorldLookup.ClearRow146(bufs.DrawPage);
        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, renderHelper.ResolvePresentViewShake());
        renderHelper.RenderHub.ModernRenderer?.CommitPresentedSnapshot();
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
    }

    private void OpenTavernRestWakeModal(ClassicFramebuffer framebuffer)
    {
        ref var rest = ref runtime.Modal.RestState;
        var restedHours = rest.PendingTavernRestHours;
        var isCountdown = rest.PendingTavernRestIsCountdown;
        rest.PendingTavernRestHours = 0;
        sim.Simulation.StepDeferredClockMinuteTick();
        sim.ClockAndRest.EndRest();
        var banner = sim.ClockAndRest.FormatActiveRestBanner(false, restedHours);
        rest.ActiveRestBannerText = banner;
        var restMsgs = renderHelper.Content.Catalog.Tables.Domains.LevelSim.RestAndVision.RestMessages;
        var roomExpiredNotFull = !isCountdown && !sim.ClockAndRest.IsRestFullyRecovered();
        var wakeMsg = isCountdown ? restMsgs.Done : (roomExpiredNotFull ? restMsgs.RoomExpired : restMsgs.Rested);
        renderHelper.RenderHub.HudRenderer.DrawRestBanner(framebuffer, banner);

        ref var df = ref runtime.Modal.DissolveFlags;
        df.ModalHasPreSavedVram = false;
        df.ModalDrawHudOnDismiss = true;
        var wakeOptions = roomExpiredNotFull
            ? new PlayMessageBoxOptions(
                0x60, ClassicFramebuffer.Height, 5, CompleteTavernRestDismiss, false, PlayMessageFont.Arena, null, false)
            : PlayMessageBoxOptions.FontA(ClassicFramebuffer.Height, CompleteTavernRestDismiss);
        messageBox.OpenMessageBox(wakeMsg, wakeOptions);
        DrainAndUpdateAudio();
    }

    private void CompleteTavernRestDismiss()
    {
        runtime.Modal.RestState.ActiveRestBannerText = null;
        session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame);
    }

    private void DrainAndUpdateAudio()
    {
        audioController.DrainLevelSounds();
        audioController.UpdateDynamicMusic();
    }
}
