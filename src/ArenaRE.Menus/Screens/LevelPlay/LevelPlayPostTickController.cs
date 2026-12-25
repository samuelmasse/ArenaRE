namespace ArenaRE;

/// <summary>Checks post-tick events: endings, death, guard alerts, Jagar warnings, riddles, level-ups, and transitions.</summary>
[Level]
public class LevelPlayPostTickController(
    AppAudio audio,
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper,
    LevelPlayMessageBoxController messageBox,
    LevelPlayTransitionController transitions,
    LevelPlayLevelUpController levelUp)
{
    /// <summary>Evaluates and dispatches the highest-priority post-tick event after a gameplay tick completes.</summary>
    public void CheckPostTickEvents()
    {
        if (TryHandlePendingExhaustion())
            return;

        if (TryHandleEndingOrDeath())
            return;

        if (sim.Doors.ConsumePendingGuardAlert() || sim.Magic.ConsumePendingGuardAlert())
            HandleGuardAlert();

        if (TryHandleJagarWarningOrRiddle())
            return;

        if (TryHandlePendingLevelUp())
            return;

        var req = sim.Doors.ConsumePendingTransition();

        if (req.HasValue)
            transitions.HandleLevelTransition(req.Value);
    }

    private bool TryHandlePendingExhaustion()
    {
        if (!sim.ClockAndRest.TryConsumePendingExhaustion(out var outcome, out var msg) || string.IsNullOrEmpty(msg))
            return false;

        if (outcome != ExhaustionOutcome.DiedInCombat)
        {
            var framebuffer = renderHelper.MenuHost.Screen;

            if (!renderHelper.MenuHost.IsModernUiActive)
            {
                var hudStart = LevelClassicHudRenderer.HudTopY * ClassicFramebuffer.Width;
                runtime.ModalBuffers.PreTickVramPixels.AsSpan(0, hudStart).CopyTo(runtime.Buffers.ModalDissolveFromPixels.AsSpan(0, hudStart));
                framebuffer.Pixels[hudStart..].CopyTo(runtime.Buffers.ModalDissolveFromPixels.AsSpan(hudStart));
                runtime.Modal.DissolveFlags.ModalHasPreSavedVram = true;
            }

            if (runtime.Core.CursorFrame.HasRenderedWorldFrame)
                runtime.Buffers.WorldHudNoCursorPixels.AsSpan().CopyTo(framebuffer.Pixels);

            framebuffer.FillRect(new(new(0, 0), new(ClassicFramebuffer.Width, LevelClassicHudRenderer.HudTopY)), 0);
            framebuffer.Pixels.CopyTo(runtime.Buffers.WorldHudNoCursorPixels);
        }

        runtime.Modal.DissolveFlags.ModalSuppressCursorOnDismiss = true;
        var capturedOutcome = outcome;
        messageBox.OpenMessageBox(
            msg,
            PlayMessageBoxOptions.Standard(
                ClassicFramebuffer.Height,
                () => sim.ClockAndRest.CompleteDeferredExhaustion(capturedOutcome)));
        return true;
    }

    private bool TryHandleEndingOrDeath()
    {
        ref var story = ref runtime.Modal.StoryState;

        if (story.PendingVictoryEnding)
        {
            story.PendingVictoryEnding = false;
            audio.StopMusic();
            transitions.FadeToEnding(true, ClassicPaletteFade.DefaultFadeOutSteps, 0);
            return true;
        }

        if (session.Player.IsDead)
        {
            if (renderHelper.MenuHost.IsModernUiActive)
            {
                renderHelper.OpenModal(ActivePlayModal.DeathScreen);
                return true;
            }

            transitions.FadeToEnding(false, ClassicPaletteFade.DefaultFadeInSteps, 0);
            return true;
        }

        return false;
    }

    private bool TryHandleJagarWarningOrRiddle()
    {
        var jagarTextId = sim.Ai.ConsumeLastJagarWarningTextId();

        if (jagarTextId > 0)
        {
            var warningIdx = Math.Max(0, jagarTextId - VisionCatalog.FirstJagarWarningTemplateId);
            var jagarReq = VisionRequest.CreateJagarWarning(warningIdx);
            renderHelper.MenuHost.Screen.Pixels.CopyTo(runtime.Buffers.SavedSubscreenRestorePixels);
            runtime.Core.CursorSave.HasSavedSubscreenRestore = true;
            transitions.StartVisionFade(
                jagarReq,
                0,
                ClassicPaletteFade.DefaultFadeOutSteps,
                ClassicPaletteFade.FastFadeRetraces);
            return true;
        }

        var riddle = sim.Doors.ConsumePendingRiddle();

        if (!riddle.HasValue)
            return false;

        runtime.Modal.ModalCursor.ActiveRiddle = riddle.Value;
        runtime.ModalBuffers.RiddleEdit.Reset(
            string.Empty,
            newMaxLength: LevelPlayModalBuffers.MaxRiddleInputLength,
            newDigitsOnly: false,
            newEscExits: true);
        runtime.ModalBuffers.RiddleEdit.SeedCarriedBlinkCounter(renderHelper.RenderHub.Renderer3D.LastSpriteDstHeight);
        renderHelper.OpenModal(ActivePlayModal.RiddlePrompt);
        return true;
    }

    private bool TryHandlePendingLevelUp()
    {
        var deferredClockLvls = sim.ClockAndRest.ConsumePendingDeferredLevelUpCount();

        if (deferredClockLvls > 0)
        {
            levelUp.OpenLevelUpNoticeModal(0, false, false, deferredClockLvls);
            return true;
        }

        var clockBonus = sim.ClockAndRest.ConsumePendingLevelUpBonusPoints();

        if (clockBonus > 0)
        {
            levelUp.OpenLevelUpNoticeModal(clockBonus, false, false, 0);
            return true;
        }

        var lvlUps = sim.Combat.ConsumePendingLevelUps();

        if (lvlUps <= 0)
            return false;

        var bonus = 0;

        for (var i = 0; i < lvlUps; i++)
            bonus += 3 + session.Rng.RollExclusive(4);

        levelUp.OpenLevelUpNoticeModal(bonus, false, false, 0);
        return true;
    }

    private void HandleGuardAlert()
    {
        if (sim.Ai.HasHostileEnemiesNearby())
            return;

        var areaKind = sim.Grid.Meta.AreaKind;
        var inCity = areaKind == ArenaAreaKind.City;
        var inGuardedInterior = areaKind == ArenaAreaKind.Interior
            && session.Geography.Place.BuildingKind is not (WorldGeography.BuildingKindCrypt or WorldGeography.BuildingKindTower);

        if (inCity || inGuardedInterior)
            sim.Ai.ScheduleGuardArrival(false);
    }
}
