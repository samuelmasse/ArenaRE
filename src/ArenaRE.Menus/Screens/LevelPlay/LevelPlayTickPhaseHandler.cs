namespace ArenaRE;

/// <summary>Executes mid-tick entry message boxes, physics-phase viewport clicks, and UI action dispatch.</summary>
[Level]
public class LevelPlayTickPhaseHandler(
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper,
    LevelPlayMessageBoxController messageBox,
    LevelPlayTickActionCoordinator tickActions,
    LevelPlayFramePresenter presenter,
    LevelPlayUiActionSnapshotter snapshotter)
{
    /// <summary>Gets whether a building interior entry box is queued for frame 0.</summary>
    public bool HasPendingEntryBox => session.State.Flags.PendingEntryBoxTextId >= 0;

    /// <summary>Displays a queued building interior entry box on frame 0 if present.</summary>
    public bool TryHandlePendingEntryBox()
    {
        if (session.State.Flags.PendingEntryBoxTextId < 0)
            return false;

        var entryBoxId = session.State.Flags.PendingEntryBoxTextId;
        session.State.Flags.PendingEntryBoxTextId = -1;
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;

        framebuffer.Clear(0);
        renderHelper.RenderHub.HudRenderer.DrawHudPanelAndBars(framebuffer);
        framebuffer.Pixels.CopyTo(bufs.ModalDissolveFromPixels);
        ref var df = ref runtime.Modal.DissolveFlags;
        df.ModalHasPreSavedVram = true;

        LevelPlayWorldLookup.ClearRow146(bufs.DrawPage);
        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, 0);
        renderHelper.RenderHub.ModernRenderer?.CommitPresentedSnapshot();
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;

        var expanded = session.TextEngine.GetRandomExpandedText(entryBoxId, session.Rng);
        var wrapped = TextFormattingRules.WrapDosText(expanded, 60);

        if (!string.IsNullOrEmpty(wrapped))
        {
            df.ModalDrawHudOnDismiss = true;
            Action onDismiss = () =>
            {
                sim.Motor.Messages.StepHudMessageTimer();
                session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame);
            };
            messageBox.OpenMessageBox(
                wrapped, new(0x60, LevelClassicHudRenderer.HudTopY, 5, onDismiss, true, PlayMessageFont.Arena, null, false));
            presenter.FinishTickTail(advancePit: false, updateMusic: false, checkPostTick: false);
            return true;
        }

        df.ModalHasPreSavedVram = false;
        return false;
    }

    /// <summary>Dispatches a physics-phase left click or Modern interact against walls, doors, and sprites.</summary>
    public bool TryHandlePhysicsInteract(
        bool interact,
        bool interactWasMouse,
        Vec2i interactCursor,
        bool deferClockMinuteTick,
        (byte TableKind, int FlashStep, short ViewBob) preRenderHurt)
    {
        if (!interact)
            return false;

        var clickPos = interactWasMouse
            ? interactCursor
            : new Vec2i(LevelClassic3DRenderer.ViewportWidth / 2, LevelClassic3DRenderer.ViewportHeight / 2);
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;
        framebuffer.Pixels.CopyTo(bufs.ModalDissolveFromPixels);
        ref var df = ref runtime.Modal.DissolveFlags;
        df.ModalHasPreSavedVram = true;
        df.ModalDrawHudOnDismiss = true;
        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, renderHelper.ResolvePresentViewShake());

        if (tickActions.HandlePhysicsPhaseViewportClick(clickPos, !interactWasMouse))
        {
            renderHelper.RenderHub.ModernRenderer?.CommitPresentedSnapshot();

            if (!sim.Doors.HasPendingTransition)
            {
                sim.Simulation.StepGuardAlertsAndCountdown();

                if (deferClockMinuteTick)
                    sim.Simulation.StepDeferredClockMinuteTick();
            }

            presenter.FinishTickTail(advancePit: !sim.Doors.HasPendingTransition, updateMusic: false, checkPostTick: true);
            return true;
        }

        df.ModalHasPreSavedVram = false;
        df.ModalDrawHudOnDismiss = false;
        return TryDispatchClickTransition(framebuffer, bufs, preRenderHurt);
    }

    /// <summary>Handles weapon toggling or snapshots VRAM and dispatches a latched <see cref="LevelUiAction"/>.</summary>
    public bool TryHandleUiActionPhase(
        LevelUiAction uiAction,
        bool uiActionFromHudBar,
        bool deferClockForPicker,
        Action stepWeaponAnimation,
        out bool drewPreMenuOverlays)
    {
        drewPreMenuOverlays = false;

        if (uiAction == LevelUiAction.ToggleWeapon)
        {
            if (!sim.Motor.IsInBoat)
            {
                sim.Motor.IsWeaponDrawn = !sim.Motor.IsWeaponDrawn;
                runtime.Core.Timing.DosWeaponFrame = LevelClassicHudRenderer.WeaponFrameDrawStart;
            }

            return false;
        }

        if (uiAction == LevelUiAction.None)
            return false;

        if (uiAction == LevelUiAction.RecastLastSpell
            && session.Player.Identity.CanCastSpells
            && session.Player.Pack.KnownSpellIds.Count > 0
            && (uint)session.Player.Hud.LastCastSpellSlot >= (uint)session.Player.Pack.KnownSpellIds.Count)
        {
            uiAction = LevelUiAction.CastSpell;
        }

        var travelGuard = uiAction == LevelUiAction.WorldMap
            ? LevelPlayWorldLookup.EvaluateActiveTravelGuard(session, sim)
            : TravelGuardFailure.None;
        drewPreMenuOverlays = snapshotter.PrepareUiActionSnapshot(
            uiAction, uiActionFromHudBar, travelGuard, stepWeaponAnimation);
        DispatchUiActionOrTravelGuard(uiAction, uiActionFromHudBar, travelGuard);
        return FinalizeUiActionPhase(uiActionFromHudBar, deferClockForPicker);
    }

    /// <summary>Applies post-trigger townsfolk slot resets and daytime street return spawning.</summary>
    public void TickTownsfolkReturnPhase()
    {
        if (sim.Doors.ConsumeWallTriggerDispatched())
            sim.Ai.ClearActivePeopleCount();

        if (!sim.Doors.HasPendingTransition)
            sim.Ai.TickTownsfolkReturn(sim.ClockAndRest.IsResting);
    }

    private bool TryDispatchClickTransition(
        ClassicFramebuffer framebuffer,
        LevelPlayBuffers bufs,
        (byte TableKind, int FlashStep, short ViewBob) preRenderHurt)
    {
        if (!sim.Doors.HasPendingTransition)
            return false;

        bufs.ModalDissolveFromPixels.AsSpan().CopyTo(framebuffer.Pixels);
        var hudStart = LevelClassicHudRenderer.HudTopY * ClassicFramebuffer.Width;
        framebuffer.Pixels.Slice(hudStart).CopyTo(bufs.WorldHudNoCursorPixels.AsSpan(hudStart));
        var prevHoldMask = runtime.Core.ModernHold.PrevTickHoldMask;

        if ((prevHoldMask & 2) != 0)
            runtime.Core.ModernHold.HoldModalOverlayUntilNextTick = true;
        else if ((prevHoldMask & 1) != 0)
            runtime.Core.ModernHold.HoldOpaqueVramUntilNextTick = true;

        var clickTransition = tickActions.ConsumePendingTransition();

        if (!clickTransition.HasValue)
            return false;

        var renderCarry = session.State.Carryover.Render;
        renderCarry.HurtTableKind = preRenderHurt.TableKind;
        renderCarry.HurtFlashStep = preRenderHurt.FlashStep;
        renderCarry.HurtViewBobOffset = preRenderHurt.ViewBob;
        presenter.FinishTickTail(advancePit: false, updateMusic: false, checkPostTick: false);
        tickActions.HandleLevelTransition(clickTransition.Value);
        return true;
    }

    private void DispatchUiActionOrTravelGuard(
        LevelUiAction uiAction,
        bool uiActionFromHudBar,
        TravelGuardFailure travelGuard)
    {
        if (uiAction == LevelUiAction.WorldMap && travelGuard != TravelGuardFailure.None)
        {
            var notice = LevelPlayWorldLookup.ResolveTravelGuardMessage(renderHelper.Content, travelGuard);
            messageBox.OpenMessageBox(notice, PlayMessageBoxOptions.Standard(LevelClassicHudRenderer.HudTopY, null));
        }
        else tickActions.HandleUiAction(uiAction, uiActionFromHudBar);

        if (uiAction == LevelUiAction.RecastLastSpell)
            TryOpenRecastCastErrorBox(uiActionFromHudBar);

        if (uiActionFromHudBar && uiAction == LevelUiAction.RecastLastSpell)
            sim.Motor.SetLevitateActive(sim.Motor.IsLevitating);
    }

    private void TryOpenRecastCastErrorBox(bool uiActionFromHudBar)
    {
        var castError = sim.Magic.ConsumePendingCastErrorMessage();

        if (string.IsNullOrEmpty(castError))
            return;

        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;
        ref var df = ref runtime.Modal.DissolveFlags;

        if (runtime.Core.CursorFrame.HasRenderedWorldFrame)
        {
            runtime.ModalBuffers.PreTickVramPixels.AsSpan().CopyTo(bufs.ModalDissolveFromPixels);
            df.ModalHasPreSavedVram = true;
        }
        else df.ModalHasPreSavedVram = false;

        sim.Simulation.StepGuardAlertsAndCountdown();
        renderHelper.RenderHub.HudRenderer.DrawPreMenuOverlays(bufs.DrawPage, !uiActionFromHudBar, true);
        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, renderHelper.ResolvePresentViewShake());
        renderHelper.RenderHub.ModernRenderer?.CommitPresentedSnapshot();
        renderHelper.RenderHub.HudRenderer.DrawHudPanelAndBars(framebuffer);
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        df.ModalDrawHudOnDismiss = true;
        df.ModalSuppressCursorOnDismiss = true;
        messageBox.OpenMessageBox(castError, PlayMessageBoxOptions.CastError(null));
    }

    private bool FinalizeUiActionPhase(bool uiActionFromHudBar, bool deferClockForPicker)
    {
        if (runtime.Core.Selection.Modal is ActivePlayModal.SpellPicker or ActivePlayModal.UseItemPicker)
            runtime.Core.Selection.PendingPickerFromHudBar = uiActionFromHudBar;

        if (runtime.Core.Selection.Modal == ActivePlayModal.CampRest)
            runtime.Core.Selection.PendingCampFromHudBar = uiActionFromHudBar;

        if (!renderHelper.MenuHost.Dissolve.IsActive)
        {
            ref var df = ref runtime.Modal.DissolveFlags;
            df.ModalHasPreSavedVram = false;
            df.ModalDrawHudOnDismiss = false;
            df.ModalSuppressCursorOnDismiss = false;
        }

        var fade = runtime.Buffers.Fade;

        if (runtime.Core.Selection.Modal == ActivePlayModal.None
            && !fade.IsFading
            && !fade.IsFadingOut
            && !runtime.Core.Timing.IsUnloaded)
        {
            return false;
        }

        if (deferClockForPicker && runtime.Core.Selection.Modal is ActivePlayModal.SpellPicker or ActivePlayModal.UseItemPicker)
        {
            runtime.Core.Selection.PendingPickerClockTick = true;
            presenter.FinishTickTail(advancePit: false, updateMusic: false, checkPostTick: false);
            return true;
        }

        if (deferClockForPicker)
            sim.Simulation.StepDeferredClockMinuteTick();

        if (runtime.Core.Selection.Modal == ActivePlayModal.CampRest)
        {
            runtime.Core.Selection.PendingCampPitTick = true;
            presenter.FinishTickTail(advancePit: false, updateMusic: false, checkPostTick: false);
            return true;
        }

        if (fade.IsFading || fade.IsFadingOut || runtime.Core.Timing.IsUnloaded)
            runtime.Modal.RestState.PendingSubstatePitTick = true;
        else session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame);

        presenter.FinishTickTail(advancePit: false, updateMusic: false, checkPostTick: false);
        return true;
    }
}
