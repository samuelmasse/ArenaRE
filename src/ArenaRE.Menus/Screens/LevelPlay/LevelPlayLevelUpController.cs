namespace ArenaRE;

/// <summary>Opens the classic level-up notice box and transitions to the Character Sheet with rolled bonus points.</summary>
[Level]
public class LevelPlayLevelUpController(
    AppAudio audio,
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper,
    LevelPlayMessageBoxController messageBox,
    LevelPlayTransitionController transitions)
{
    /// <summary>Presents the level-up marble box and fades into the Character Sheet upon dismissal.</summary>
    public void OpenLevelUpNoticeModal(
        int bonusPoints,
        bool advancePitOnExit,
        bool runDeferredClockOnExit,
        int deferredLevelsGained)
    {
        audio.PlaySfx("FANFARE1.VOC", 1f, 0f);
        var notice = renderHelper.Content.Catalog.Tables.Domains.UiScreens.PlayUi.Hud.LevelNoticeText;
        PrepareLevelUpDissolveBackdrop(advancePitOnExit);

        ref var df = ref runtime.Modal.DissolveFlags;
        df.ModalDrawHudOnDismiss = advancePitOnExit;
        df.ModalSuppressCursorOnDismiss = true;
        Action onDismiss = () => FinishLevelUpDismiss(
            bonusPoints, advancePitOnExit, runDeferredClockOnExit, deferredLevelsGained);
        messageBox.OpenMessageBox(
            notice,
            new(0x60, runtime.Core.CursorSave.ActiveClipBottom, 5, onDismiss, false, PlayMessageFont.Arena, null, false));
    }

    private void PrepareLevelUpDissolveBackdrop(bool advancePitOnExit)
    {
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;
        var mb = runtime.ModalBuffers;

        if (!advancePitOnExit && runtime.Core.CursorFrame.HasRenderedWorldFrame)
        {
            var hudStart = LevelClassicHudRenderer.HudTopY * ClassicFramebuffer.Width;
            mb.PreTickVramPixels.AsSpan(0, hudStart).CopyTo(bufs.ModalDissolveFromPixels.AsSpan(0, hudStart));
            framebuffer.Pixels[hudStart..].CopyTo(bufs.ModalDissolveFromPixels.AsSpan(hudStart));
        }
        else framebuffer.Pixels.CopyTo(bufs.ModalDissolveFromPixels);

        runtime.Modal.DissolveFlags.ModalHasPreSavedVram = true;
        bufs.WorldHudNoCursorPixels.AsSpan().CopyTo(framebuffer.Pixels);

        if (!advancePitOnExit)
        {
            var rowStart = (LevelClassicHudRenderer.HudTopY - 1) * ClassicFramebuffer.Width;
            mb.DrawPageRow146Scratch.AsSpan().CopyTo(framebuffer.Pixels.Slice(rowStart, ClassicFramebuffer.Width));
        }

        renderHelper.RenderHudOverlaysPreservingWeapon(
            framebuffer, renderHelper.RenderHub.Input.CursorPosition, true, -1, HudRenderOptions.OverlaysOnlyNoEffectMessage);
    }

    private void FinishLevelUpDismiss(
        int bonusPoints,
        bool advancePitOnExit,
        bool runDeferredClockOnExit,
        int deferredLevelsGained)
    {
        if (advancePitOnExit)
        {
            runtime.Modal.RestState.PendingSubstatePitTick = true;
        }
        else
        {
            ref var cs = ref runtime.Core.CursorSave;
            cs.IsLiveLevelUpReturn = true;
            cs.PendingLiveLevelUpInterfaceRedraw =
                session.Player.Hud.HudPortraitDirtySerial != runtime.Core.Timing.LastTickStartHudDirtySerial;
        }

        if (runDeferredClockOnExit)
            runtime.Modal.RestState.PendingRestClockMinuteTick = true;

        var resolvedBonus = deferredLevelsGained > 0
            ? sim.ClockAndRest.RollDeferredLevelUpBonusPoints(deferredLevelsGained)
            : bonusPoints;
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;
        transitions.FadeToCharSheet(
            resolvedBonus,
            ClassicPaletteFade.DefaultFadeOutSteps,
            ClassicPaletteFade.FastFadeRetraces);
    }
}
