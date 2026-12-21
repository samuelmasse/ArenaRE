namespace ArenaRE;

/// <summary>Executes the fixed-step 18.2 Hz classic 3D gameplay loop tick in authentic engine order.</summary>
[Level]
public class LevelPlayFrameRunner(
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayLootHub loot,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper,
    LevelPlayTickActionCoordinator tickActions,
    LevelPlayFramePresenter presenter,
    LevelPlayTickPhaseHandler phaseHandler)
{
    private const double TickEpsilon = 1e-9;

    /// <summary>Polls gameplay inputs, latches edge triggers, and advances 18.2 Hz ticks for <paramref name="delta"/>.</summary>
    public void StepGameplayInputAndTicks(double delta)
    {
        var menuHost = renderHelper.MenuHost;
        var overlayCapturing = menuHost.IsOverlayCapturingInput;

        if (!overlayCapturing)
            PollFieldRestInterruptKeys();

        var isResting = sim.ClockAndRest.IsResting;
        var hasModernInput = runtime.Core.ModernInput.HasOverride;
        var (movement, action) = hasModernInput
            ? ConsumeModernGameplayInput(isResting, overlayCapturing)
            : renderHelper.RenderHub.Input.Poll(
                allowWorldInput: !isResting && !overlayCapturing,
                allowViewportCursor: isResting && !overlayCapturing,
                blockMouseClicks: !menuHost.CanAcceptRawClick);
        LatchEdgeTriggeredInputs(in movement, action);

        ref var timing = ref runtime.Core.Timing;
        timing.FrameAccumulatorSeconds = Math.Min(
            timing.FrameAccumulatorSeconds + Math.Max(0.0, delta),
            LevelSimulation.SecondsPerGameFrame * 4.0);

        if (hasModernInput && IsInstantModernUiAction(runtime.Core.LatchedInput.PendingUiActionLatched)
            && timing.FrameAccumulatorSeconds + TickEpsilon < LevelSimulation.SecondsPerGameFrame)
            timing.FrameAccumulatorSeconds = LevelSimulation.SecondsPerGameFrame;

        while (timing.FrameAccumulatorSeconds + TickEpsilon >= LevelSimulation.SecondsPerGameFrame)
        {
            timing.FrameAccumulatorSeconds = Math.Max(0.0, timing.FrameAccumulatorSeconds - LevelSimulation.SecondsPerGameFrame);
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

    private static bool IsInstantModernUiAction(LevelUiAction action) => action is LevelUiAction.OptionsMenu
        or LevelUiAction.CharacterSheet or LevelUiAction.Automap or LevelUiAction.Logbook or LevelUiAction.WorldMap
        or LevelUiAction.StatusBox or LevelUiAction.CastSpell or LevelUiAction.UseItem or LevelUiAction.CampRest;

    private void PollFieldRestInterruptKeys()
    {
        if (!sim.ClockAndRest.IsResting)
            return;

        var controls = renderHelper.MenuHost.Controls;
        var mouse = renderHelper.MenuHost.Mouse;

        if (controls.MenuRescan.WasPressed)
        {
            runtime.Modal.RestState.ActiveFieldRestInterruptRequested = true;
            runtime.Core.LatchedInput.PendingUiActionLatched = LevelUiAction.CampRest;
        }
        else if (controls.MenuAdvance.WasPressed
            || controls.MenuCancel.WasPressed
            || (renderHelper.MenuHost.CanAcceptRawClick && (mouse.IsMainPressed() || mouse.IsSecondaryPressed())))
        {
            runtime.Modal.RestState.ActiveFieldRestInterruptRequested = true;
        }
    }

    private void LatchEdgeTriggeredInputs(in LevelControlInput movement, LevelUiAction action)
    {
        ref var latched = ref runtime.Core.LatchedInput;

        if (movement.JumpPressed)
        {
            latched.PendingJumpLatched = true;
            latched.PendingRunningJumpLatched |= movement.RunningJump;
        }

        if (movement.InteractPressed)
        {
            var input = renderHelper.RenderHub.Input;
            latched.PendingInteractLatched = true;
            latched.PendingInteractWasMouse = input.LastInteractWasMouseClick;
            latched.PendingInteractCursor = input.CursorPosition;
        }

        if (action != LevelUiAction.None && action != LevelUiAction.AttackSwing)
            latched.PendingUiActionLatched = action;
    }

    private void StepSingleDosGameFrame(LevelControlInput continuousMovement)
    {
        var latched = ConsumeLatchedTickInputs();
        renderHelper.MenuHost.Screen.Pixels.CopyTo(runtime.ModalBuffers.PreTickVramPixels);
        var tickStartHudDirtySerial = session.Player.Hud.HudPortraitDirtySerial;
        runtime.Core.Timing.LastTickStartHudDirtySerial = tickStartHudDirtySerial;

        sim.Simulation.StepPreRender();
        renderHelper.RenderHub.ModernRenderer?.CapturePreTickSnapshot();
        var prePhysicsTile = RenderDrawPageAndStepStaleActors();
        DrawHudBarsBeforePhysics(ref tickStartHudDirtySerial);

        var isFieldResting = sim.ClockAndRest.IsResting;
        var suppressViewportCursor = sim.Motor.IsFalling || sim.Motor.IsJumping;
        runtime.Core.CursorFrame.LastTickSuppressViewportCursor = suppressViewportCursor;
        runtime.Core.CursorFrame.HasShakenViewportCursorFrame = false;
        var deferClockForPicker = !isFieldResting
            && !latched.PendingInteractLatched
            && session.State.Flags.PendingEntryBoxTextId < 0
            && runtime.Modal.RestState.PendingTavernRestStepsRemaining <= 0
            && latched.PendingUiActionLatched is LevelUiAction.CastSpell or LevelUiAction.UseItem;
        StepPostRenderPhysics(
            continuousMovement,
            isFieldResting,
            deferClockForPicker,
            latched.PendingJumpLatched,
            latched.PendingRunningJumpLatched);

        if (TryHandleEarlyTransitionOrPendingRest(isFieldResting, latched.PendingUiActionLatched))
        {
            if (deferClockForPicker)
                sim.Simulation.StepDeferredClockMinuteTick();

            return;
        }

        if (phaseHandler.TryHandlePendingEntryBox()
            || phaseHandler.TryHandlePhysicsInteract(
                latched.PendingInteractLatched,
                latched.PendingInteractWasMouse,
                latched.PendingInteractCursor))
        {
            return;
        }

        if (phaseHandler.TryHandleUiActionPhase(
                latched.PendingUiActionLatched,
                deferClockForPicker,
                StepWeaponAnimationFrame,
                out var drewPreMenuOverlays))
            return;

        if (deferClockForPicker)
            sim.Simulation.StepDeferredClockMinuteTick();

        phaseHandler.TickTownsfolkReturnPhase();

        if (!drewPreMenuOverlays)
        {
            if (renderHelper.RenderHub.Renderer3D.DeferFogOverlayToPostPhysics && renderHelper.RenderHub.LightEngine.IsFogOverlayActive)
                renderHelper.RenderHub.LightEngine.ApplyFogOverlay(runtime.Buffers.DrawPage, LevelClassic3DRenderer.ViewportHeight - 1);

            StepWeaponAnimationFrame();
        }

        if (latched.PendingActorClickPos.HasValue && tickActions.HasDeferredSpriteHit(latched.PendingActorClickPos.Value))
        {
            if (presenter.TryPresentDeferredActorClick(
                latched.PendingActorClickPos.Value,
                prePhysicsTile,
                tickStartHudDirtySerial,
                suppressViewportCursor))
            {
                return;
            }
        }
        else if (presenter.TryPresentNormalFrame(prePhysicsTile, tickStartHudDirtySerial, suppressViewportCursor, drewPreMenuOverlays))
        {
            return;
        }

        presenter.FinishTickTail(advancePit: !sim.Doors.HasPendingTransition, updateMusic: true, checkPostTick: true);
    }

    private PlayLatchedInputState ConsumeLatchedTickInputs()
    {
        ref var latched = ref runtime.Core.LatchedInput;
        var snapshot = latched;
        latched.PendingJumpLatched = false;
        latched.PendingRunningJumpLatched = false;
        latched.PendingInteractLatched = false;
        latched.PendingInteractWasMouse = false;
        latched.PendingUiActionLatched = LevelUiAction.None;
        latched.PendingActorClickPos = null;
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = false;
        runtime.Core.ModernHold.HoldOpaqueVramUntilNextTick = false;
        runtime.Core.ModernHold.HoldModalOverlayUntilNextTick = false;
        return snapshot;
    }

    private Vec2i RenderDrawPageAndStepStaleActors()
    {
        var prePhysicsCam = sim.Motor.CameraPosition;
        var prePhysicsTile = new Vec2i(prePhysicsCam.X >> 7, prePhysicsCam.Y >> 7);
        var framebuffer = renderHelper.MenuHost.Screen;
        var drawPage = runtime.Buffers.DrawPage;
        var r3d = renderHelper.RenderHub.Renderer3D;

        drawPage.SetPaletteRgb6(framebuffer.PaletteRgb6);
        r3d.DosFrameCounter = Math.Max(0, sim.Ai.FrameCounter - 1);
        r3d.SuppressLiveCreatures = sim.ClockAndRest.IsResting;
        r3d.RenderWorld(drawPage);
        r3d.SuppressLiveCreatures = false;

        if (r3d.DosFrameCounter == 0 && session.State.Carryover.StaleColumnListActors.Count > 0)
            StepStaleColumnListActors(prePhysicsTile, r3d.DetailRings);

        framebuffer.SetPaletteRgb6(drawPage.PaletteRgb6);
        return prePhysicsTile;
    }

    private void StepStaleColumnListActors(Vec2i prePhysicsTile, int detailRings)
    {
        uint occupiedSlots = 0;
        var curEnts = loot.ActorBag.Ents;

        for (var i = 0; i < curEnts.Length; i++)
        {
            var cur = curEnts[i];

            if (cur.IsAlive && cur.HasActorSlot && (uint)cur.ActorSlot < 32u)
                occupiedSlots |= 1u << cur.ActorSlot;
        }

        var carryover = session.State.Carryover;

        foreach (var stale in carryover.StaleColumnListActors)
        {
            var staleSlot = stale.Slot;
            var staleCol = stale.Position.X >> 7;
            var staleRow = stale.Position.Y >> 7;

            if ((uint)staleSlot >= (uint)carryover.ActorSlotFrames.Length)
                continue;

            if (staleSlot < 32 && (occupiedSlots & (1u << staleSlot)) != 0)
                continue;

            if (!sim.Grid.InBounds(staleCol, staleRow))
                continue;

            if (Math.Max(Math.Abs(staleCol - prePhysicsTile.X), Math.Abs(staleRow - prePhysicsTile.Y)) > detailRings)
                continue;

            carryover.ActorSlotFrames[staleSlot] = (carryover.ActorSlotFrames[staleSlot] + 1) & 0xFF;
        }

        carryover.StaleColumnListActors.Clear();
    }

    private void DrawHudBarsBeforePhysics(ref int tickStartHudDirtySerial)
    {
        var hud = renderHelper.RenderHub.HudRenderer;

        if (!sim.ClockAndRest.IsResting && hud.FreezePortraitRecovery)
        {
            hud.FreezePortraitRecovery = false;
            session.Player.Hud.HudPortraitDirty = true;
            tickStartHudDirtySerial++;
        }

        hud.DrawHudPanelAndBars(renderHelper.MenuHost.Screen);
    }

    private void StepPostRenderPhysics(
        LevelControlInput continuousMovement,
        bool isFieldResting,
        bool deferClockForPicker,
        bool jump,
        bool runningJump)
    {
        var input = renderHelper.RenderHub.Input;
        var hasModern = runtime.Core.ModernInput.HasOverride;
        var tickMovement = isFieldResting
            ? default
            : new LevelControlInput(
                new(
                    continuousMovement.Forward,
                    continuousMovement.Strafe,
                    continuousMovement.Turn,
                    hasModern ? (jump ? 1 : -1) : input.ActiveCursorRegion,
                    !hasModern && input.IsLeftMouseDown,
                    !hasModern && input.IsLeftMouseReleased,
                    jump,
                    runningJump,
                    !hasModern && continuousMovement.Motor.IsCoasting),
                false);
        sim.Simulation.StepPostRender(tickMovement, false, isFieldResting || deferClockForPicker);
    }

    private bool TryHandleEarlyTransitionOrPendingRest(bool isFieldResting, LevelUiAction uiAction)
    {
        var earlyTransition = tickActions.ConsumePendingTransition();

        if (earlyTransition.HasValue && !tickActions.TryPerformInPlaceFloorChange(earlyTransition.Value.Kind))
        {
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

        if (runtime.Modal.RestState.ActiveFieldRestInterruptRequested && uiAction == LevelUiAction.CampRest)
        {
            tickActions.StepImmediateCampHotkeySlice();
            return false;
        }

        tickActions.StepActiveFieldRestFrame();
        return true;
    }

    private void StepWeaponAnimationFrame()
    {
        var render = renderHelper.RenderHub;
        var (mdx, mdy) = render.Input.ConsumeRawMouseDelta();
        ref var timing = ref runtime.Core.Timing;

        if (timing.WeaponClassNeedsReloadAfterCast && render.HudRenderer.SpellCastAnimTicks == 0)
        {
            timing.WeaponClassNeedsReloadAfterCast = false;
            timing.DosWeaponFrame = 0;
        }

        var rightHeld = runtime.Core.ModernInput.HasOverride
            ? runtime.Core.ModernInput.AttackSwingHeld
            : render.Input.IsRightMouseDown;
        var drawnWepFrame = render.HudRenderer.WillDrawSpellCastHandsThisTick
            ? -1
            : sim.Combat.StepDosWeaponFrame(
                ref timing.DosWeaponFrame,
                ref timing.IsWeaponSwinging,
                rightHeld,
                mdx,
                mdy);
        render.HudRenderer.ExplicitDosWeaponFrame = timing.WeaponClassNeedsReloadAfterCast ? -1 : drawnWepFrame;
    }

    private (LevelControlInput Movement, LevelUiAction Action) ConsumeModernGameplayInput(bool isResting, bool overlayCapturing)
    {
        ref var modern = ref runtime.Core.ModernInput;

        if (isResting || overlayCapturing)
            return (default, LevelUiAction.None);

        var movement = modern.Movement;
        var action = modern.Action;
        modern.Action = LevelUiAction.None;

        if (modern.PendingSwingDx != 0 || modern.PendingSwingDy != 0)
        {
            renderHelper.RenderHub.Input.InjectMouseDelta(modern.PendingSwingDx, modern.PendingSwingDy);
            modern.PendingSwingDx = 0;
            modern.PendingSwingDy = 0;
        }

        return (movement, action);
    }
}
