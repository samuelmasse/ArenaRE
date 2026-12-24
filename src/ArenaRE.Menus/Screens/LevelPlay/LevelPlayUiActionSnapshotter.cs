namespace ArenaRE;

/// <summary>Captures pre-subscreen restore buffers and pre-modal dissolve backdrops before UI action dispatch.</summary>
[Level]
public class LevelPlayUiActionSnapshotter(
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper)
{
    /// <summary>
    /// Prepares subscreen or inline-modal snapshots for <paramref name="uiAction"/>; returns true if pre-menu overlays were drawn.
    /// </summary>
    public bool PrepareUiActionSnapshot(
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
            CaptureFullScreenSubscreenSnapshot(framebuffer, bufs, uiActionFromHudBar);
            return false;
        }

        var opensInlineModal = uiAction is LevelUiAction.OptionsMenu or LevelUiAction.StatusBox or LevelUiAction.CampRest
            || (uiAction == LevelUiAction.CastSpell && session.Player.Identity.CanCastSpells)
            || (uiAction == LevelUiAction.UseItem && HasAnyUsableInventoryItem())
            || (uiAction == LevelUiAction.WorldMap && travelGuard != TravelGuardFailure.None);

        if (!opensInlineModal)
            return false;

        CaptureInlineModalSnapshot(framebuffer, bufs, uiAction, uiActionFromHudBar, stepWeaponAnimation);
        return true;
    }

    private void CaptureFullScreenSubscreenSnapshot(
        ClassicFramebuffer framebuffer, LevelPlayBuffers bufs, bool uiActionFromHudBar)
    {
        var render = renderHelper.RenderHub;
        var fogDeferred = render.Renderer3D.DeferFogOverlayToPostPhysics && render.LightEngine.IsFogOverlayActive;

        if (!uiActionFromHudBar && fogDeferred)
        {
            render.LightEngine.ApplyFogOverlay(bufs.DrawPage, LevelClassic3DRenderer.ViewportHeight - 1);
            runtime.Core.CursorSave.PendingPostSubscreenFogOverlay = false;
        }
        else runtime.Core.CursorSave.PendingPostSubscreenFogOverlay = uiActionFromHudBar && fogDeferred;

        if (!uiActionFromHudBar)
            render.HudRenderer.DrawHudMessage(bufs.DrawPage);

        sim.Motor.Messages.StepHudMessageTimer();

        bufs.WorldHudNoCursorPixels.AsSpan().CopyTo(bufs.SavedSubscreenRestorePixels);
        var viewBytes = LevelClassicHudRenderer.HudTopY * ClassicFramebuffer.Width;
        bufs.DrawPage.Pixels[..viewBytes].CopyTo(bufs.SavedSubscreenRestorePixels);
        runtime.Core.CursorSave.HasSavedSubscreenRestore = true;

        if (!renderHelper.MenuHost.IsModernUiActive && runtime.Core.CursorFrame.HasRenderedWorldFrame)
            framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);

        sim.Simulation.StepGuardAlertsAndCountdown();
    }

    private void CaptureInlineModalSnapshot(
        ClassicFramebuffer framebuffer,
        LevelPlayBuffers bufs,
        LevelUiAction uiAction,
        bool uiActionFromHudBar,
        Action stepWeaponAnimation)
    {
        var render = renderHelper.RenderHub;
        var fogDeferred = render.Renderer3D.DeferFogOverlayToPostPhysics && render.LightEngine.IsFogOverlayActive;

        if (uiAction == LevelUiAction.StatusBox && uiActionFromHudBar)
            runtime.Core.CursorSave.PendingPostSubscreenFogOverlay = fogDeferred;
        else
        {
            runtime.Core.CursorSave.PendingPostSubscreenFogOverlay = false;

            if (fogDeferred)
                render.LightEngine.ApplyFogOverlay(bufs.DrawPage, LevelClassic3DRenderer.ViewportHeight - 1);
        }

        var deferWeaponForHudBarPicker = uiActionFromHudBar
            && uiAction is LevelUiAction.UseItem or LevelUiAction.CastSpell or LevelUiAction.CampRest;

        if (!deferWeaponForHudBarPicker)
            stepWeaponAnimation();

        sim.Simulation.StepGuardAlertsAndCountdown();
        render.HudRenderer.DrawPreMenuOverlays(bufs.DrawPage, !uiActionFromHudBar, !deferWeaponForHudBarPicker);
        ref var df = ref runtime.Modal.DissolveFlags;

        if (runtime.Core.CursorFrame.HasRenderedWorldFrame)
        {
            runtime.ModalBuffers.PreTickVramPixels.AsSpan().CopyTo(bufs.ModalDissolveFromPixels);
            df.ModalHasPreSavedVram = true;
        }

        df.ModalDrawHudOnDismiss = true;
        df.ModalSuppressCursorOnDismiss = true;
        var isUnshakenModal = uiAction is LevelUiAction.CastSpell or LevelUiAction.UseItem
            or LevelUiAction.CampRest or LevelUiAction.StatusBox;

        if (!isUnshakenModal)
            LevelPlayWorldLookup.ClearRow146(bufs.DrawPage);

        var shake = isUnshakenModal ? 0 : renderHelper.ResolvePresentViewShake();
        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, shake);
        render.ModernRenderer?.CommitPresentedSnapshot();
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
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
