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
    LevelPlayFramePresenter presenter)
{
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
        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, renderHelper.ResolvePresentViewShake());
        renderHelper.RenderHub.ModernRenderer?.CommitPresentedSnapshot();
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;

        var expanded = session.TextEngine.GetRandomExpandedText(entryBoxId, session.Rng);
        var wrapped = TextFormattingRules.WrapDosText(expanded, 60);

        if (!string.IsNullOrEmpty(wrapped))
        {
            df.ModalDrawHudOnDismiss = true;
            messageBox.OpenMessageBox(
                wrapped,
                new(
                    0x60,
                    LevelClassicHudRenderer.HudTopY,
                    5,
                    () => session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame),
                    true,
                    PlayMessageFont.Arena,
                    null,
                    false));
            presenter.FinishTickTail(advancePit: false, updateMusic: true, checkPostTick: false);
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

            if (deferClockMinuteTick && !sim.Doors.HasPendingTransition)
                sim.Simulation.StepDeferredClockMinuteTick();

            presenter.FinishTickTail(advancePit: !sim.Doors.HasPendingTransition, updateMusic: true, checkPostTick: true);
            return true;
        }

        df.ModalHasPreSavedVram = false;
        df.ModalDrawHudOnDismiss = false;

        if (sim.Doors.HasPendingTransition)
        {
            bufs.ModalDissolveFromPixels.AsSpan().CopyTo(framebuffer.Pixels);
            var clickTransition = tickActions.ConsumePendingTransition();

            if (clickTransition.HasValue)
            {
                var renderCarry = session.State.Carryover.Render;
                renderCarry.HurtTableKind = preRenderHurt.TableKind;
                renderCarry.HurtFlashStep = preRenderHurt.FlashStep;
                renderCarry.HurtViewBobOffset = preRenderHurt.ViewBob;
                presenter.FinishTickTail(advancePit: false, updateMusic: true, checkPostTick: false);
                tickActions.HandleLevelTransition(clickTransition.Value);
                return true;
            }
        }

        return false;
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
        drewPreMenuOverlays = PrepareUiActionSnapshot(uiAction, uiActionFromHudBar, travelGuard, stepWeaponAnimation);

        if (uiAction == LevelUiAction.WorldMap && travelGuard != TravelGuardFailure.None)
        {
            var notice = LevelPlayWorldLookup.ResolveTravelGuardMessage(renderHelper.Content, travelGuard);
            messageBox.OpenMessageBox(notice, PlayMessageBoxOptions.Standard(LevelClassicHudRenderer.HudTopY, null));
        }
        else tickActions.HandleUiAction(uiAction, uiActionFromHudBar);

        if (uiAction == LevelUiAction.RecastLastSpell)
        {
            var castError = sim.Magic.ConsumePendingCastErrorMessage();

            if (!string.IsNullOrEmpty(castError))
            {
                var framebuffer = renderHelper.MenuHost.Screen;
                var bufs = runtime.Buffers;
                ref var df = ref runtime.Modal.DissolveFlags;

                if (runtime.Core.CursorFrame.HasRenderedWorldFrame)
                {
                    runtime.ModalBuffers.PreTickVramPixels.AsSpan().CopyTo(bufs.ModalDissolveFromPixels);
                    df.ModalHasPreSavedVram = true;
                }
                else df.ModalHasPreSavedVram = false;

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
        }

        if (uiActionFromHudBar && uiAction == LevelUiAction.RecastLastSpell)
            sim.Motor.SetLevitateActive(sim.Motor.IsLevitating);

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

    /// <summary>Applies post-trigger townsfolk slot resets and daytime street return spawning.</summary>
    public void TickTownsfolkReturnPhase()
    {
        if (sim.Doors.ConsumeWallTriggerDispatched())
            sim.Ai.ClearActivePeopleCount();

        if (!sim.Doors.HasPendingTransition)
            sim.Ai.TickTownsfolkReturn(sim.ClockAndRest.IsResting);
    }

    private bool PrepareUiActionSnapshot(
        LevelUiAction uiAction,
        bool uiActionFromHudBar,
        TravelGuardFailure travelGuard,
        Action stepWeaponAnimation)
    {
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;
        var isFullScreenSubscreen = (uiAction == LevelUiAction.CharacterSheet && !sim.Magic.HasPendingCast)
            || uiAction is LevelUiAction.Automap or LevelUiAction.Logbook
            || (uiAction == LevelUiAction.WorldMap && travelGuard == TravelGuardFailure.None);

        if (isFullScreenSubscreen)
        {
            bufs.WorldHudNoCursorPixels.AsSpan().CopyTo(bufs.SavedSubscreenRestorePixels);
            var viewBytes = LevelClassicHudRenderer.HudTopY * ClassicFramebuffer.Width;
            bufs.DrawPage.Pixels[..viewBytes].CopyTo(bufs.SavedSubscreenRestorePixels);
            runtime.Core.CursorSave.HasSavedSubscreenRestore = true;

            if (!renderHelper.MenuHost.IsModernUiActive && runtime.Core.CursorFrame.HasRenderedWorldFrame)
                framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);

            return false;
        }

        var opensInlineModal = uiAction is LevelUiAction.OptionsMenu
            or LevelUiAction.StatusBox
            or LevelUiAction.CampRest
            || (uiAction == LevelUiAction.CastSpell && session.Player.Identity.CanCastSpells)
            || (uiAction == LevelUiAction.UseItem && HasAnyUsableInventoryItem())
            || (uiAction == LevelUiAction.WorldMap && travelGuard != TravelGuardFailure.None);

        if (!opensInlineModal)
            return false;

        var render = renderHelper.RenderHub;

        if (render.Renderer3D.DeferFogOverlayToPostPhysics && render.LightEngine.IsFogOverlayActive)
            render.LightEngine.ApplyFogOverlay(bufs.DrawPage, LevelClassic3DRenderer.ViewportHeight - 1);

        var deferWeaponForHudBarPicker = uiActionFromHudBar
            && uiAction is LevelUiAction.UseItem or LevelUiAction.CastSpell;

        if (!deferWeaponForHudBarPicker)
            stepWeaponAnimation();

        render.HudRenderer.DrawPreMenuOverlays(bufs.DrawPage, !uiActionFromHudBar, !deferWeaponForHudBarPicker);

        ref var df = ref runtime.Modal.DissolveFlags;

        if (runtime.Core.CursorFrame.HasRenderedWorldFrame)
        {
            runtime.ModalBuffers.PreTickVramPixels.AsSpan().CopyTo(bufs.ModalDissolveFromPixels);
            df.ModalHasPreSavedVram = true;
        }

        df.ModalDrawHudOnDismiss = true;
        df.ModalSuppressCursorOnDismiss = true;

        if (uiAction is not (LevelUiAction.CastSpell or LevelUiAction.UseItem or LevelUiAction.CampRest or LevelUiAction.StatusBox))
            LevelPlayWorldLookup.ClearRow146(bufs.DrawPage);

        var shake = uiAction is LevelUiAction.CastSpell or LevelUiAction.UseItem or LevelUiAction.CampRest or LevelUiAction.StatusBox
            ? 0
            : renderHelper.ResolvePresentViewShake();
        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, shake);
        render.ModernRenderer?.CommitPresentedSnapshot();
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        return true;
    }

    private bool HasAnyUsableInventoryItem()
    {
        var inv = session.Player.Pack.Inventory;

        for (var i = 0; i < inv.Length; i++)
        {
            if (sim.Magic.ItemHasEffect(i))
                return true;
        }

        return false;
    }
}
