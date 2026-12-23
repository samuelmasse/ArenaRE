namespace ArenaRE;

/// <summary>Executes the fixed-step 18.2 Hz classic 3D gameplay loop tick in authentic engine order.</summary>
[Level]
public class LevelPlayFrameRunner(
    LevelPlaySimulationHub sim,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper,
    LevelPlayTickActionCoordinator tickActions,
    LevelPlayFramePresenter presenter,
    LevelPlayTickPhaseHandler phaseHandler,
    LevelPlayTickWorldStepper worldStepper,
    LevelPlayInputPoller inputPoller)
{
    private const double TickEpsilon = 1e-9;

    /// <summary>Resolves a deferred sprite click that survived a Spell Picker modal on the same tick.</summary>
    public bool TryResolvePostPickerActorClick(Vec2i clickPos) =>
        tickActions.HasDeferredSpriteHit(clickPos) && tickActions.HandleDeferredActorOrObjectClick(clickPos);

    /// <summary>Polls gameplay inputs, latches edge triggers, and advances 18.2 Hz ticks for <paramref name="delta"/>.</summary>
    public void StepGameplayInputAndTicks(double delta)
    {
        var stepSeconds = inputPoller.ResolveStepSeconds();
        var movement = inputPoller.PollAndLatch(delta, stepSeconds, out var hasModernInput);
        AdvanceTickAccumulator(delta, stepSeconds, hasModernInput, movement);
    }

    private void AdvanceTickAccumulator(
        double delta,
        double stepSeconds,
        bool hasModernInput,
        LevelControlInput movement)
    {
        ref var timing = ref runtime.Core.Timing;
        timing.FrameAccumulatorSeconds = Math.Min(
            timing.FrameAccumulatorSeconds + Math.Max(0.0, delta),
            stepSeconds * 4.0);

        if (hasModernInput
            && inputPoller.IsInstantModernUiAction(runtime.Core.LatchedInput.PendingUiActionLatched)
            && timing.FrameAccumulatorSeconds + TickEpsilon < stepSeconds)
        {
            timing.FrameAccumulatorSeconds = stepSeconds;
        }

        while (timing.FrameAccumulatorSeconds + TickEpsilon >= stepSeconds)
        {
            timing.FrameAccumulatorSeconds = Math.Max(0.0, timing.FrameAccumulatorSeconds - stepSeconds);
            StepSingleDosGameFrame(movement);

            if (runtime.Core.Selection.Modal != ActivePlayModal.None
                || renderHelper.MenuHost.Dissolve.IsActive
                || runtime.Buffers.Fade.IsFadingOut
                || runtime.Core.Timing.IsUnloaded)
            {
                timing.FrameAccumulatorSeconds = 0.0;
                break;
            }
        }
    }

    private void StepSingleDosGameFrame(LevelControlInput continuousMovement)
    {
        var latched = inputPoller.ConsumeLatchedTickInputs();
        renderHelper.MenuHost.Screen.Pixels.CopyTo(runtime.ModalBuffers.PreTickVramPixels);
        var tickStartHudDirtySerial = worldStepper.CurrentHudPortraitDirtySerial;
        runtime.Core.Timing.LastTickStartHudDirtySerial = tickStartHudDirtySerial;

        sim.Simulation.StepPreRender();

        if (sim.Combat.HasPendingSurrenderMessage
            && presenter.TryOpenPendingSurrenderBox(
                () => CompleteTickAfterPreRender(continuousMovement, latched, tickStartHudDirtySerial)))
        {
            return;
        }

        CompleteTickAfterPreRender(continuousMovement, latched, tickStartHudDirtySerial);
    }

    private void CompleteTickAfterPreRender(
        LevelControlInput continuousMovement,
        PlayLatchedInputState latched,
        int tickStartHudDirtySerial)
    {
        var preRenderHurt = worldStepper.CapturePreRenderHurt();
        var pre = StepPrePhaseRenderAndPhysics(continuousMovement, latched, ref tickStartHudDirtySerial);
        var mid = RunMidTickPhases(
            latched, pre.IsFieldResting, pre.DeferClockForInteract, pre.DeferClockForPicker, preRenderHurt);

        if (mid.TickEndedEarly)
            return;

        FinishTickPresentation(
            latched,
            pre.PrePhysicsTile,
            tickStartHudDirtySerial,
            pre.SuppressViewportCursor,
            pre.SuppressBarCursor,
            mid.DeferKeyboardWeaponToggle,
            mid.DeferKeyboardPilfer,
            mid.DrewPreMenuOverlays);
    }

    private (Vec2i PrePhysicsTile, bool IsFieldResting, bool SuppressViewportCursor, bool SuppressBarCursor,
        bool DeferClockForInteract, bool DeferClockForPicker) StepPrePhaseRenderAndPhysics(
        LevelControlInput continuousMovement,
        PlayLatchedInputState latched,
        ref int tickStartHudDirtySerial)
    {
        var prePhysicsTile = worldStepper.RenderDrawPageAndStepStaleActors();
        renderHelper.RenderHub.ModernRenderer?.CapturePreTickSnapshot();
        renderHelper.RenderHub.LightEngine.UpdatePlayerLightRadius();
        worldStepper.DrawHudBarsBeforePhysics(ref tickStartHudDirtySerial);
        runtime.Core.Timing.LastTickStartHudDirtySerial = tickStartHudDirtySerial;
        sim.Motor.Messages.SyncStickyPrompt(
            sim.Magic.OpenSpellPower > 0,
            renderHelper.Content.Catalog.Tables.Domains.LevelSim.RestAndVision.MagicMessages.PromptTouch);

        var isFieldResting = sim.ClockAndRest.IsResting;
        var suppressViewportCursor = sim.Motor.IsFalling || sim.Motor.IsJumping;
        var suppressBarCursor = suppressViewportCursor || sim.Motor.Physics.HasFlag(PlayerPhysicsFlags.JumpCooldown);
        var prevViewportBit = runtime.Core.CursorFrame.LastTickSuppressViewportCursor ? (byte)2 : (byte)0;
        runtime.Core.CursorSave.PrevTickCursorSuppressMask =
            (byte)((runtime.Core.CursorSave.PrevTickCursorSuppressMask & ~2) | prevViewportBit);
        runtime.Core.CursorFrame.LastTickSuppressViewportCursor = suppressViewportCursor;
        runtime.Core.CursorFrame.HasShakenViewportCursorFrame = false;
        var noPendingIntro = !phaseHandler.HasPendingEntryBox
            && runtime.Modal.RestState.PendingTavernRestStepsRemaining <= 0;
        var deferClockForInteract = !isFieldResting && noPendingIntro && latched.PendingInteractLatched;
        var deferClockForPicker = !latched.PendingInteractLatched
            && noPendingIntro
            && latched.PendingUiActionLatched is LevelUiAction.CastSpell or LevelUiAction.UseItem;
        worldStepper.StepPostRenderOutdoorLight();
        worldStepper.StepPostRenderPhysics(
            continuousMovement, isFieldResting, deferClockForPicker || deferClockForInteract,
            latched.PendingJumpLatched, latched.PendingRunningJumpLatched);
        renderHelper.RenderHub.Renderer3D.UpdateTempWallsFrame();
        return (prePhysicsTile, isFieldResting, suppressViewportCursor, suppressBarCursor,
            deferClockForInteract, deferClockForPicker);
    }

    private (bool TickEndedEarly, bool DeferKeyboardWeaponToggle, bool DeferKeyboardPilfer, bool DrewPreMenuOverlays)
        RunMidTickPhases(
            PlayLatchedInputState latched,
            bool isFieldResting,
            bool deferClockForInteract,
            bool deferClockForPicker,
            (byte TableKind, int FlashStep, short ViewBob) preRenderHurt)
    {
        if (TryHandleEarlyTransitionOrPendingRest(isFieldResting, latched.PendingUiActionLatched, deferClockForPicker, preRenderHurt))
        {
            if (!isFieldResting && (deferClockForPicker || deferClockForInteract))
                sim.Simulation.StepDeferredClockMinuteTick();

            return (true, false, false, false);
        }

        if (phaseHandler.TryHandlePendingEntryBox()
            || phaseHandler.TryHandlePhysicsInteract(
                latched.PendingInteractLatched, latched.PendingInteractWasMouse,
                latched.PendingInteractCursor, deferClockForInteract, preRenderHurt))
        {
            return (true, false, false, false);
        }

        if (deferClockForInteract)
            sim.Simulation.StepDeferredClockMinuteTick();

        var deferKeyboardWeaponToggle = latched.PendingUiActionLatched == LevelUiAction.ToggleWeapon
            && !latched.PendingUiActionFromHudBar;
        var deferKeyboardPilfer = latched.PendingUiActionLatched == LevelUiAction.Pilfer
            && !latched.PendingUiActionFromHudBar;
        var preWeaponUiAction = deferKeyboardWeaponToggle || deferKeyboardPilfer
            ? LevelUiAction.None
            : latched.PendingUiActionLatched;

        if (TryDispatchUiActionWithDeferredClick(latched, preWeaponUiAction, deferClockForPicker, out var drewPreMenuOverlays))
            return (true, false, false, false);

        if (deferClockForPicker)
            sim.Simulation.StepDeferredClockMinuteTick();

        return (false, deferKeyboardWeaponToggle, deferKeyboardPilfer, drewPreMenuOverlays);
    }

    private bool TryDispatchUiActionWithDeferredClick(
        PlayLatchedInputState latched,
        LevelUiAction preWeaponUiAction,
        bool deferClockForPicker,
        out bool drewPreMenuOverlays)
    {
        if (!phaseHandler.TryHandleUiActionPhase(
            preWeaponUiAction, latched.PendingUiActionFromHudBar, deferClockForPicker,
            worldStepper.StepWeaponAnimationFrame, out drewPreMenuOverlays))
        {
            return false;
        }

        if (runtime.Core.Selection.Modal == ActivePlayModal.SpellPicker
            && latched.PendingActorClickPos.HasValue
            && !renderHelper.MenuHost.IsModernUiActive)
        {
            runtime.Core.LatchedInput.PendingActorClickPos = latched.PendingActorClickPos;
        }

        return true;
    }

    private void FinishTickPresentation(
        PlayLatchedInputState latched,
        Vec2i prePhysicsTile,
        int tickStartHudDirtySerial,
        bool suppressViewportCursor,
        bool suppressBarCursor,
        bool deferKeyboardWeaponToggle,
        bool deferKeyboardPilfer,
        bool drewPreMenuOverlays)
    {
        phaseHandler.TickTownsfolkReturnPhase();

        if (!drewPreMenuOverlays)
        {
            var render = renderHelper.RenderHub;

            if (render.Renderer3D.DeferFogOverlayToPostPhysics && render.LightEngine.IsFogOverlayActive)
                render.LightEngine.ApplyFogOverlay(runtime.Buffers.DrawPage, LevelClassic3DRenderer.ViewportHeight - 1);

            worldStepper.StepWeaponAnimationFrame();
        }

        if (deferKeyboardWeaponToggle && !sim.Motor.IsInBoat)
        {
            sim.Motor.IsWeaponDrawn = !sim.Motor.IsWeaponDrawn;
            runtime.Core.Timing.DosWeaponFrame = LevelClassicHudRenderer.WeaponFrameDrawStart;
        }

        if (latched.PendingActorClickPos.HasValue && tickActions.HasDeferredSpriteHit(latched.PendingActorClickPos.Value))
        {
            if (presenter.TryPresentDeferredActorClick(
                latched.PendingActorClickPos.Value, prePhysicsTile, tickStartHudDirtySerial, suppressViewportCursor))
            {
                return;
            }
        }
        else if (presenter.TryPresentNormalFrame(
            prePhysicsTile, tickStartHudDirtySerial, suppressViewportCursor, suppressBarCursor, drewPreMenuOverlays))
        {
            return;
        }

        if (deferKeyboardPilfer)
            sim.Doors.ArmPilfering();

        presenter.FinishTickTail(advancePit: !sim.Doors.HasPendingTransition, updateMusic: true, checkPostTick: true);
    }

    private bool TryHandleEarlyTransitionOrPendingRest(
        bool isFieldResting,
        LevelUiAction uiAction,
        bool deferClockForPicker,
        (byte TableKind, int FlashStep, short ViewBob) preRenderHurt)
    {
        var earlyTransition = tickActions.ConsumePendingTransition();

        if (earlyTransition.HasValue && !worldStepper.TryPerformInPlaceFloorChangeWithHold(earlyTransition.Value.Kind))
        {
            worldStepper.RestorePreRenderHurt(preRenderHurt);
            presenter.FinishTickTail(advancePit: false, updateMusic: true, checkPostTick: false);
            tickActions.HandleLevelTransition(earlyTransition.Value);
            return true;
        }

        if (runtime.Modal.RestState.PendingTavernRestStepsRemaining > 0)
        {
            tickActions.StepPendingTavernRestTick();
            return true;
        }

        if (!isFieldResting)
            return false;

        if (uiAction != LevelUiAction.None
            && !runtime.Modal.RestState.ActiveFieldRestInterruptRequested
            && sim.Ai.LatchedNearCreatureCount <= 0)
        {
            return tickActions.TryStepFieldRestBeforeUiAction(uiAction, deferClockForPicker);
        }

        tickActions.StepActiveFieldRestFrame();
        return true;
    }
}
