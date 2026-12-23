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

    /// <summary>Resolves a deferred sprite click that survived a Spell Picker modal on the same tick.</summary>
    public bool TryResolvePostPickerActorClick(Vec2i clickPos) =>
        tickActions.HasDeferredSpriteHit(clickPos) && tickActions.HandleDeferredActorOrObjectClick(clickPos);

    /// <summary>Polls gameplay inputs, latches edge triggers, and advances 18.2 Hz ticks for <paramref name="delta"/>.</summary>
    public void StepGameplayInputAndTicks(double delta)
    {
        var menuHost = renderHelper.MenuHost;
        var overlayCapturing = menuHost.IsOverlayCapturingInput;

        if (!overlayCapturing)
            PollFieldRestInterruptKeys();

        var isResting = sim.ClockAndRest.IsResting;
        var hasModernInput = runtime.Core.ModernInput.HasOverride;
        var frameDelay = menuHost.IsModernUiActive ? 0 : menuHost.RenderSettings.FrameDelay;
        var stepSeconds = LevelSimulation.SecondsPerGameFrame + frameDelay * WorldClock.SecondsPerPitTick;
        var nextAccumulator = Math.Min(
            runtime.Core.Timing.FrameAccumulatorSeconds + Math.Max(0.0, delta),
            stepSeconds * 4.0);
        var willStepTick = nextAccumulator + TickEpsilon >= stepSeconds;
        var (movement, action) = hasModernInput
            ? ConsumeModernGameplayInput(isResting, overlayCapturing)
            : renderHelper.RenderHub.Input.Poll(
                allowWorldInput: !isResting && !overlayCapturing,
                allowViewportCursor: isResting && !overlayCapturing,
                blockMouseClicks: !menuHost.CanAcceptRawClick,
                keyboard: menuHost.Keyboard,
                willStepTick: willStepTick);
        LatchEdgeTriggeredInputs(in movement, action);

        if (sim.Grid.Meta.IsLoadedFromSave
            && !sim.Motor.Physics.HasFlag(PlayerPhysicsFlags.HasSteppedPhysics)
            && !runtime.Core.ModernHold.HoldOpaqueVramUntilNextTick
            && runtime.Core.CursorFrame.SuppressCursorUntilNextTick)
        {
            var prevUntilNextBit = runtime.Core.CursorFrame.SuppressCursorUntilNextTick ? (byte)1 : (byte)0;
            runtime.Core.CursorSave.PrevTickCursorSuppressMask =
                (byte)((runtime.Core.CursorSave.PrevTickCursorSuppressMask & ~1) | prevUntilNextBit);
            runtime.Core.CursorFrame.SuppressCursorUntilNextTick = false;
        }

        ref var timing = ref runtime.Core.Timing;
        timing.FrameAccumulatorSeconds = Math.Min(
            timing.FrameAccumulatorSeconds + Math.Max(0.0, delta),
            stepSeconds * 4.0);

        if (hasModernInput && IsInstantModernUiAction(runtime.Core.LatchedInput.PendingUiActionLatched)
            && timing.FrameAccumulatorSeconds + TickEpsilon < stepSeconds)
            timing.FrameAccumulatorSeconds = stepSeconds;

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

    private static bool IsInstantModernUiAction(LevelUiAction action) => action is LevelUiAction.OptionsMenu
        or LevelUiAction.CharacterSheet or LevelUiAction.Automap or LevelUiAction.Logbook or LevelUiAction.WorldMap
        or LevelUiAction.StatusBox or LevelUiAction.CastSpell or LevelUiAction.UseItem or LevelUiAction.CampRest;

    private void PollFieldRestInterruptKeys()
    {
        if (!sim.ClockAndRest.IsResting)
            return;

        var menuHost = renderHelper.MenuHost;
        var controls = menuHost.Controls;
        var mouse = menuHost.Mouse;

        if (menuHost.CanAcceptRawClick && (mouse.IsMainPressed() || mouse.IsSecondaryPressed()))
            runtime.Modal.RestState.ActiveFieldRestInterruptRequested = true;
        else if (menuHost.IsModernUiActive && (controls.MenuAdvance.WasPressed || controls.MenuCancel.WasPressed))
            runtime.Modal.RestState.ActiveFieldRestInterruptRequested = true;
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
            latched.PendingInteractCursor = input.ViewportCursorPosition;
        }

        if (action != LevelUiAction.None && action != LevelUiAction.AttackSwing)
        {
            latched.PendingUiActionLatched = action;
            latched.PendingUiActionFromHudBar = renderHelper.RenderHub.Input.LastUiActionWasHudBarClick;
        }
    }

    private void StepSingleDosGameFrame(LevelControlInput continuousMovement)
    {
        var latched = ConsumeLatchedTickInputs();
        renderHelper.MenuHost.Screen.Pixels.CopyTo(runtime.ModalBuffers.PreTickVramPixels);
        var tickStartHudDirtySerial = session.Player.Hud.HudPortraitDirtySerial;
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
        var renderCarry = session.State.Carryover.Render;
        var preRenderHurt = (renderCarry.HurtTableKind, renderCarry.HurtFlashStep, renderCarry.HurtViewBobOffset);
        var prePhysicsTile = RenderDrawPageAndStepStaleActors();
        renderHelper.RenderHub.ModernRenderer?.CapturePreTickSnapshot();
        renderHelper.RenderHub.LightEngine.UpdatePlayerLightRadius();
        DrawHudBarsBeforePhysics(ref tickStartHudDirtySerial);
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
        var deferClockForInteract = !isFieldResting
            && session.State.Flags.PendingEntryBoxTextId < 0
            && runtime.Modal.RestState.PendingTavernRestStepsRemaining <= 0
            && latched.PendingInteractLatched;
        var deferClockForPicker = !latched.PendingInteractLatched
            && session.State.Flags.PendingEntryBoxTextId < 0
            && runtime.Modal.RestState.PendingTavernRestStepsRemaining <= 0
            && latched.PendingUiActionLatched is LevelUiAction.CastSpell or LevelUiAction.UseItem;
        StepPostRenderOutdoorLight();
        StepPostRenderPhysics(
            continuousMovement,
            isFieldResting,
            deferClockForPicker || deferClockForInteract,
            latched.PendingJumpLatched,
            latched.PendingRunningJumpLatched);
        renderHelper.RenderHub.Renderer3D.UpdateTempWallsFrame();

        if (TryHandleEarlyTransitionOrPendingRest(
            isFieldResting,
            latched.PendingUiActionLatched,
            deferClockForPicker,
            preRenderHurt))
        {
            if (!isFieldResting && (deferClockForPicker || deferClockForInteract))
                sim.Simulation.StepDeferredClockMinuteTick();

            return;
        }

        if (phaseHandler.TryHandlePendingEntryBox()
            || phaseHandler.TryHandlePhysicsInteract(
                latched.PendingInteractLatched,
                latched.PendingInteractWasMouse,
                latched.PendingInteractCursor,
                deferClockForInteract,
                preRenderHurt))
        {
            return;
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

        if (phaseHandler.TryHandleUiActionPhase(
                preWeaponUiAction,
                latched.PendingUiActionFromHudBar,
                deferClockForPicker,
                StepWeaponAnimationFrame,
                out var drewPreMenuOverlays))
        {
            if (runtime.Core.Selection.Modal == ActivePlayModal.SpellPicker
                && latched.PendingActorClickPos.HasValue
                && !renderHelper.MenuHost.IsModernUiActive)
            {
                runtime.Core.LatchedInput.PendingActorClickPos = latched.PendingActorClickPos;
            }

            return;
        }

        if (deferClockForPicker)
            sim.Simulation.StepDeferredClockMinuteTick();

        phaseHandler.TickTownsfolkReturnPhase();

        if (!drewPreMenuOverlays)
        {
            if (renderHelper.RenderHub.Renderer3D.DeferFogOverlayToPostPhysics && renderHelper.RenderHub.LightEngine.IsFogOverlayActive)
                renderHelper.RenderHub.LightEngine.ApplyFogOverlay(runtime.Buffers.DrawPage, LevelClassic3DRenderer.ViewportHeight - 1);

            StepWeaponAnimationFrame();
        }

        if (deferKeyboardWeaponToggle && !sim.Motor.IsInBoat)
        {
            sim.Motor.IsWeaponDrawn = !sim.Motor.IsWeaponDrawn;
            runtime.Core.Timing.DosWeaponFrame = LevelClassicHudRenderer.WeaponFrameDrawStart;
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
        else if (presenter.TryPresentNormalFrame(
            prePhysicsTile,
            tickStartHudDirtySerial,
            suppressViewportCursor,
            suppressBarCursor,
            drewPreMenuOverlays))
        {
            return;
        }

        if (deferKeyboardPilfer)
            sim.Doors.ArmPilfering();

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
        latched.PendingUiActionFromHudBar = false;
        latched.PendingActorClickPos = null;
        var prevUntilNextBit = runtime.Core.CursorFrame.SuppressCursorUntilNextTick ? (byte)1 : (byte)0;
        runtime.Core.CursorSave.PrevTickCursorSuppressMask =
            (byte)((runtime.Core.CursorSave.PrevTickCursorSuppressMask & ~1) | prevUntilNextBit);
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = false;
        runtime.Core.ModernHold.HoldOpaqueVramUntilNextTick = false;
        runtime.Core.ModernHold.HoldOpaqueVramDuringModal = false;
        runtime.Core.ModernHold.HoldModalOverlayUntilNextTick = false;
        runtime.Core.ModernHold.HoldBlankViewportWithOverlaysUntilNextTick = false;
        return snapshot;
    }

    private Vec2i RenderDrawPageAndStepStaleActors()
    {
        var prePhysicsCam = sim.Motor.CameraPosition;
        var prePhysicsTile = new Vec2i(prePhysicsCam.X >> 7, prePhysicsCam.Y >> 7);
        sim.Motor.SyncClassicSoundListener();
        var framebuffer = renderHelper.MenuHost.Screen;
        var drawPage = runtime.Buffers.DrawPage;
        var r3d = renderHelper.RenderHub.Renderer3D;

        drawPage.SetPaletteRgb6(framebuffer.PaletteRgb6);
        r3d.DosFrameCounter = Math.Max(0, sim.Ai.FrameCounter - 1);
        r3d.SuppressLiveCreatures = sim.ClockAndRest.IsResting;
        renderHelper.RenderHub.ModernRenderer?.CapturePreDrawEntitySnapshots();
        r3d.RenderWorld(drawPage);
        r3d.SuppressLiveCreatures = false;

        if (r3d.DosFrameCounter == 0 && session.State.Carryover.StaleColumnListActors.Count > 0)
            StepStaleColumnListActors(prePhysicsTile, r3d.DetailRings);

        framebuffer.SetPaletteRgb6(drawPage.PaletteRgb6);
        return prePhysicsTile;
    }

    private void StepPostRenderOutdoorLight()
    {
        var framebuffer = renderHelper.MenuHost.Screen;
        var lightEngine = renderHelper.RenderHub.LightEngine;
        var skyRenderer = renderHelper.RenderHub.SkyRenderer;
        lightEngine.UpdateOutdoorLight(framebuffer);

        if (lightEngine.NeedsSkyObjectRebuild)
        {
            skyRenderer.RebuildSkyObjects();
            lightEngine.AcknowledgeSkyObjectRebuild();
        }

        if (lightEngine.NeedsWaterRelight)
            lightEngine.AcknowledgeWaterRelight();

        skyRenderer.UpdateOutdoorLight(framebuffer);
        runtime.Buffers.DrawPage.SetPaletteRgb6(framebuffer.PaletteRgb6);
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
            ? new LevelControlInput(
                new(
                    continuousMovement.Forward,
                    continuousMovement.Strafe,
                    continuousMovement.Turn,
                    hasModern ? -1 : input.ActiveCursorRegion,
                    false,
                    false,
                    false,
                    false,
                    !hasModern && continuousMovement.Motor.IsCoasting),
                false)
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
        var suppressInteriorLevelUp = runtime.Core.LoadFlags.IsInteriorLevelUpSuppressed;
        var hadPendingLevelFlag = false;
        var hadPlayerPendingLevel = false;

        if (suppressInteriorLevelUp)
        {
            hadPendingLevelFlag = (session.State.Flags.PendingFlags & LevelClockRules.PendingFlagLevelCheck) != 0;
            hadPlayerPendingLevel = session.Player.Status.PendingLevelCheck;
            session.State.Flags.PendingFlags =
                (ushort)(session.State.Flags.PendingFlags & ~LevelClockRules.PendingFlagLevelCheck);
            session.Player.Status.PendingLevelCheck = false;
        }

        sim.Motor.SetInPlaceFloorChangeHandler(TryPerformInPlaceFloorChangeWithHold);

        try
        {
            sim.Simulation.StepPostRender(tickMovement, false, isFieldResting || deferClockForPicker);
        }
        finally
        {
            sim.Motor.SetInPlaceFloorChangeHandler(null);

            if (suppressInteriorLevelUp)
            {
                if (hadPendingLevelFlag)
                    session.State.Flags.PendingFlags |= LevelClockRules.PendingFlagLevelCheck;

                if (hadPlayerPendingLevel)
                    session.Player.Status.PendingLevelCheck = true;
            }
        }
    }

    private bool TryHandleEarlyTransitionOrPendingRest(
        bool isFieldResting,
        LevelUiAction uiAction,
        bool deferClockForPicker,
        (byte TableKind, int FlashStep, short ViewBob) preRenderHurt)
    {
        var earlyTransition = tickActions.ConsumePendingTransition();

        if (earlyTransition.HasValue && !TryPerformInPlaceFloorChangeWithHold(earlyTransition.Value.Kind))
        {
            var renderCarry = session.State.Carryover.Render;
            renderCarry.HurtTableKind = preRenderHurt.TableKind;
            renderCarry.HurtFlashStep = preRenderHurt.FlashStep;
            renderCarry.HurtViewBobOffset = preRenderHurt.ViewBob;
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

    private bool TryPerformInPlaceFloorChangeWithHold(LevelTransitionKind kind)
    {
        if (!tickActions.TryPerformInPlaceFloorChange(kind))
            return false;

        if (!renderHelper.MenuHost.IsModernUiActive)
        {
            runtime.Core.ModernHold.HoldOpaqueVramUntilNextTick = true;
            runtime.Core.ModernHold.HoldOpaqueVramDuringModal = true;
        }

        return true;
    }

    private void StepWeaponAnimationFrame() =>
        StepWeaponAnimationFrame(session, sim, renderHelper.RenderHub, runtime);

    /// <summary>Advances the classic weapon/hands animation frame and updates HUD first-person render state.</summary>
    public static void StepWeaponAnimationFrame(
        WorldSession session,
        LevelPlaySimulationHub sim,
        LevelPlayRenderHub render,
        LevelPlayRuntime runtime)
    {
        var (mdx, mdy) = render.Input.ConsumeRawMouseDelta();
        ref var timing = ref runtime.Core.Timing;

        if (timing.WeaponClassNeedsReloadAfterCast && render.HudRenderer.SpellCastAnimTicks == 0)
        {
            timing.WeaponClassNeedsReloadAfterCast = false;
            timing.DosWeaponFrame = 0;
        }

        if (!render.HudRenderer.WillDrawSpellCastHandsThisTick && !sim.Motor.IsInBoat)
        {
            var weaponClass = LevelCombatInventoryRules.ComputeWeaponClass(session.Player.Pack.Inventory);

            if (weaponClass != timing.LastLoadedWeaponType)
            {
                timing.LastLoadedWeaponType = weaponClass;
                timing.DosWeaponFrame = 0;
            }
        }

        var rightHeld = runtime.Core.ModernInput.HasOverride
            ? runtime.Core.ModernInput.AttackSwingHeld
            : render.Input.IsRightMouseDown;
        var cursorPos = render.Input.CursorPosition;
        var aimCursorX = render.Input.ResolveAimCursorX(render.Input.ViewportCursorPosition.X);
        var bowAimReady = cursorPos.Y < LevelClassicHudRenderer.HudTopY;
        var preStepWeapon = session.Player.Pack.GetEquippedWeapon();
        var preStepWeaponType = preStepWeapon.IsOccupied ? preStepWeapon.ResolveBaseType() : -1;
        var skipWeaponFrame = render.HudRenderer.WillDrawSpellCastHandsThisTick || sim.Magic.HasPendingCast;
        var drawnWepFrame = skipWeaponFrame
            ? -1
            : sim.Combat.StepDosWeaponFrame(
                ref timing.DosWeaponFrame,
                ref timing.IsWeaponSwinging,
                rightHeld,
                mdx,
                mdy,
                aimCursorX,
                bowAimReady);
        render.HudRenderer.BowReloadTicks = sim.Combat.BowCooldownTicks;
        render.HudRenderer.ExplicitDosWeaponFrame = timing.WeaponClassNeedsReloadAfterCast ? -1 : drawnWepFrame;
        render.HudRenderer.ExplicitDosWeaponType = !timing.WeaponClassNeedsReloadAfterCast && drawnWepFrame >= 0
            ? preStepWeaponType
            : null;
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
