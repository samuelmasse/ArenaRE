namespace ArenaRE;

/// <summary>Drives the Loot Window, Spell Picker bar-list, and Use Item bar-list modal overlays.</summary>
[Level]
public class LevelPlayPickerModalController(
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayLootHub loot,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper,
    LevelPlayMessageBoxController messageBox,
    LevelPlayLootInteraction lootInteraction,
    LevelPlayTransitionController transitions)
{
    /// <summary>Gets the active floor/corpse loot pile when <see cref="ActivePlayModal.LootWindow"/> is open.</summary>
    public LootPileData? ModernGetActiveLootPile() => loot.LootRegistry.TryGet(runtime.Core.Selection.ActiveLootIndex);

    /// <summary>Collects a single row from the active loot pile for Modern UI.</summary>
    public void ModernCollectLootRow(int row)
    {
        var pile = ModernGetActiveLootPile();

        if (pile == null || pile.IsEmpty)
        {
            runtime.Core.Selection.Modal = ActivePlayModal.None;
            return;
        }

        lootInteraction.CollectLootRow(pile, row);

        if (pile.IsEmpty)
            runtime.Core.Selection.Modal = ActivePlayModal.None;
    }

    /// <summary>Collects all remaining gold and items from the active loot pile for Modern UI.</summary>
    public void ModernTakeAllLoot()
    {
        var pile = ModernGetActiveLootPile();

        if (pile == null)
        {
            runtime.Core.Selection.Modal = ActivePlayModal.None;
            return;
        }

        var guard = 64;

        while (!pile.IsEmpty && guard-- > 0)
        {
            var before = (pile.Gold > 0 ? 1 : 0) + pile.Items.Count;
            lootInteraction.CollectLootRow(pile, 0);

            if (((pile.Gold > 0 ? 1 : 0) + pile.Items.Count) >= before)
                break;
        }

        if (pile.IsEmpty)
            runtime.Core.Selection.Modal = ActivePlayModal.None;
    }

    /// <summary>Casts known spell slot <paramref name="knownIndex"/> directly from Modern Spell Picker.</summary>
    public void ModernCastSpellIndex(int knownIndex)
    {
        var known = session.Player.Pack.KnownSpellIds;

        if ((uint)knownIndex >= (uint)known.Count)
            return;

        session.Player.Hud.LastCastSpellSlot = knownIndex;
        sim.Magic.SelectedSpellId = known[knownIndex];
        runtime.Core.Selection.Modal = ActivePlayModal.None;
        PresentAfterSpellPickerClose(known[knownIndex], null);
    }

    /// <summary>Uses inventory slot <paramref name="inventorySlot"/> directly from Modern Use Item Picker.</summary>
    public void ModernUseInventorySlot(int inventorySlot)
    {
        var outcome = sim.Magic.TryUseInventoryItem(inventorySlot);
        runtime.Core.Selection.Modal = ActivePlayModal.None;
        FlushPendingPickerClockTick();

        if (outcome == MagicUseItemOutcome.OghmaUsed)
            transitions.FadeToCharSheet(50, ClassicPaletteFade.DefaultFadeInSteps, 0);
    }

    /// <summary>Closes the active picker or loot modal back to live gameplay.</summary>
    public void ModernClose()
    {
        runtime.Core.Selection.Modal = ActivePlayModal.None;
        FlushPendingPickerClockTick();
    }

    /// <summary>Polls item selection and Escape/right-click closing on the floor Loot Window.</summary>
    public void UpdateLootModal()
    {
        var pile = loot.LootRegistry.TryGet(runtime.Core.Selection.ActiveLootIndex);

        if (pile == null || pile.IsEmpty)
        {
            runtime.Core.Selection.Modal = ActivePlayModal.None;
            return;
        }

        var menuHost = renderHelper.MenuHost;

        if (menuHost.Controls.MenuCancel.WasPressed || (menuHost.CanAcceptRawClick && menuHost.Mouse.IsSecondaryPressed()))
        {
            runtime.Core.Selection.Modal = ActivePlayModal.None;
            RestorePreLootModalFrame();
            FlushPendingPickerClockTick();
            return;
        }

        var rowCount = (pile.Gold > 0 ? 1 : 0) + pile.Items.Count;
        var chosen = PollListSelection(rowCount, requireDoubleClick: false);

        if (chosen >= 0)
        {
            lootInteraction.CollectLootRow(pile, chosen);

            if (runtime.Core.Selection.Modal == ActivePlayModal.None)
            {
                RestorePreLootModalFrame();
                FlushPendingPickerClockTick();
            }
        }
    }

    /// <summary>Polls known-spell selection and commits self-cast or armed targeted casts.</summary>
    public void UpdateSpellPickerModal(Func<Vec2i, bool> onDeferredActorClick)
    {
        var known = session.Player.Pack.KnownSpellIds;

        var menuHost = renderHelper.MenuHost;

        if (menuHost.Controls.MenuCancel.WasPressed
            || (menuHost.CanAcceptRawClick && menuHost.Mouse.IsSecondaryPressed())
            || known.Count == 0)
        {
            var openedFromHudBar = runtime.Core.Selection.PendingPickerFromHudBar;
            runtime.Core.Selection.Modal = ActivePlayModal.None;
            runtime.Core.Selection.PendingPickerFromHudBar = false;
            runtime.Core.LatchedInput.PendingActorClickPos = null;
            FinishPickerCancelFrame(openedFromHudBar);
            return;
        }

        var chosen = PollListSelection(known.Count, requireDoubleClick: true);

        if ((uint)chosen >= (uint)known.Count)
            return;

        var sortedNames = new List<string>(known.Count);
        var sortedOrder = new List<int>(known.Count);
        LevelPlayPickerModalRenderer.BuildSortedSpellEntries(session, sortedNames, sortedOrder);
        var knownIdx = sortedOrder[chosen];
        session.Player.Hud.LastCastSpellSlot = knownIdx;
        sim.Magic.SelectedSpellId = known[knownIdx];
        runtime.Core.Selection.Modal = ActivePlayModal.None;
        PresentAfterSpellPickerClose(known[knownIdx], onDeferredActorClick);
    }

    /// <summary>Polls usable potion/enchanted-item selection and triggers Oghma Infinium if used.</summary>
    public void UpdateUseItemModal()
    {
        var menuHost = renderHelper.MenuHost;

        if (menuHost.Controls.MenuCancel.WasPressed || (menuHost.CanAcceptRawClick && menuHost.Mouse.IsSecondaryPressed()))
        {
            var cancelFromHudBar = runtime.Core.Selection.PendingPickerFromHudBar;
            runtime.Core.Selection.Modal = ActivePlayModal.None;
            runtime.Core.Selection.PendingPickerFromHudBar = false;
            FinishPickerCancelFrame(cancelFromHudBar);
            return;
        }

        var slots = new List<int>();
        var inv = session.Player.Pack.Inventory;

        for (var i = 0; i < inv.Length; i++)
        {
            if (renderHelper.ModalRenderer.IsInventorySlotUsable(i))
                slots.Add(i);
        }

        var chosen = PollListSelection(slots.Count, requireDoubleClick: true);

        if ((uint)chosen >= (uint)slots.Count)
            return;

        var openedFromHudBar = runtime.Core.Selection.PendingPickerFromHudBar;
        var isOghma = session.Player.Pack.Inventory[slots[chosen]].RawType == LevelMagicConstants.ArtifactOghmaInfinium;

        if (!isOghma)
            renderHelper.RenderHub.HudRenderer.DrawHudPanelAndBars(renderHelper.MenuHost.Screen);

        if (!openedFromHudBar)
            sim.Motor.Messages.StepHudMessageTimer();

        var outcome = sim.Magic.TryUseInventoryItem(slots[chosen]);
        runtime.Core.Selection.Modal = ActivePlayModal.None;

        if (openedFromHudBar)
        {
            runtime.Core.Selection.PendingPickerFromHudBar = false;
            sim.Motor.SetLevitateActive(sim.Motor.IsLevitating);
        }

        FlushPendingPickerClockTick();

        if (outcome == MagicUseItemOutcome.OghmaUsed)
        {
            transitions.FadeToCharSheet(50, ClassicPaletteFade.DefaultFadeInSteps, 0);
            return;
        }

        PresentAfterUseItemPickerClose(openedFromHudBar);

        if (openedFromHudBar && !menuHost.IsModernUiActive)
            renderHelper.RenderHub.Input.LatchHudPickerReturnLeftButton();
    }

    private void RestorePreLootModalFrame()
    {
        if (renderHelper.MenuHost.IsModernUiActive || !runtime.Core.CursorFrame.HasRenderedWorldFrame)
            return;

        var render = renderHelper.RenderHub;
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;
        bufs.WorldHudNoCursorPixels.AsSpan().CopyTo(framebuffer.Pixels);
        LevelPlayWorldLookup.ClearRow146(framebuffer);
        ref readonly var mc = ref runtime.Modal.ModalCursor;

        if (!runtime.Core.CursorFrame.LastTickSuppressViewportCursor
            && mc.ModalOpenCursorPos.Y < LevelClassicHudRenderer.HudTopY)
        {
            render.HudRenderer.DrawCursorOverlay(framebuffer, mc.ModalOpenCursorPos, mc.ModalOpenCursorRegion);
        }

        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;
    }

    private void FlushPendingPickerClockTick()
    {
        if (!runtime.Core.Selection.PendingPickerClockTick)
            return;

        runtime.Core.Selection.PendingPickerClockTick = false;
        sim.Simulation.StepDeferredClockMinuteTick();

        if (sim.ClockAndRest.IsResting)
        {
            var framebuffer = renderHelper.MenuHost.Screen;
            var lightEngine = renderHelper.RenderHub.LightEngine;
            var sky = renderHelper.RenderHub.SkyRenderer;
            lightEngine.UpdateOutdoorLight(framebuffer);

            if (lightEngine.NeedsSkyObjectRebuild)
            {
                sky.RebuildSkyObjects();
                lightEngine.AcknowledgeSkyObjectRebuild();
            }

            if (lightEngine.NeedsWaterRelight)
                lightEngine.AcknowledgeWaterRelight();

            sky.UpdateSkyColors(framebuffer);
            sky.UpdateOutdoorLight(framebuffer);
            runtime.Buffers.DrawPage.SetPaletteRgb6(framebuffer.PaletteRgb6);
        }

        session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame);
    }

    private void PresentAfterUseItemPickerClose(bool openedFromHudBar)
    {
        var render = renderHelper.RenderHub;
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;

        runtime.Core.CursorFrame.BarCursorShown = false;

        var camTile = new Vec2i(sim.Motor.CameraPosition.X >> 7, sim.Motor.CameraPosition.Y >> 7);

        if (openedFromHudBar)
        {
            LevelPlayFrameRunner.StepWeaponAnimationFrame(session, sim, render, runtime);
            render.HudRenderer.DrawFirstPersonOverlay(bufs.DrawPage);
            render.HudRenderer.DrawHudMessage(bufs.DrawPage);
        }

        render.HudRenderer.DrawPostMenuOverlays(bufs.DrawPage, camTile, true, !sim.ClockAndRest.IsResting);

        if (openedFromHudBar)
            sim.Motor.Messages.StepTimers(camTile);
        else
            sim.Motor.Messages.StepLevelAndEffectTimers(camTile);

        var viewShake = renderHelper.ResolvePresentViewShake();
        TryRedrawDirtyHudInterface(framebuffer, bufs.DrawPage, viewShake);

        LevelPlayWorldLookup.ClearRow146(bufs.DrawPage);
        ref readonly var mc = ref runtime.Modal.ModalCursor;

        if (!runtime.Core.CursorFrame.LastTickSuppressViewportCursor
            && mc.ModalOpenCursorPos.Y < LevelClassicHudRenderer.HudTopY)
            render.HudRenderer.DrawCursorOverlay(bufs.DrawPage, mc.ModalOpenCursorPos, mc.ModalOpenCursorRegion);

        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, viewShake);
        render.ModernRenderer?.CommitPresentedSnapshot();
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;
    }

    private void FinishPickerCancelFrame(bool openedFromHudBar)
    {
        renderHelper.RenderHub.HudRenderer.DrawHudPanelAndBars(renderHelper.MenuHost.Screen);

        if (!openedFromHudBar)
            sim.Motor.Messages.StepHudMessageTimer();
        else
            sim.Motor.SetLevitateActive(sim.Motor.IsLevitating);

        FlushPendingPickerClockTick();
        PresentAfterUseItemPickerClose(openedFromHudBar);
        renderHelper.RenderHub.Input.ResetTransientState();

        if (!renderHelper.MenuHost.IsModernUiActive && openedFromHudBar)
            renderHelper.RenderHub.Input.LatchHudPickerReturnLeftButton();
    }

    private void PresentAfterSpellPickerClose(int spellId, Func<Vec2i, bool>? onDeferredActorClick)
    {
        var render = renderHelper.RenderHub;
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;

        var openedFromHudBar = runtime.Core.Selection.PendingPickerFromHudBar;
        render.HudRenderer.DrawHudPanelAndBars(framebuffer);
        runtime.Core.CursorFrame.BarCursorShown = false;

        if (!openedFromHudBar)
            sim.Motor.Messages.StepHudMessageTimer();

        sim.Magic.BeginTargetedPlayerCast(spellId);

        var castError = sim.Magic.ConsumePendingCastErrorMessage();

        if (!string.IsNullOrEmpty(castError))
        {
            runtime.Core.LatchedInput.PendingActorClickPos = null;
            ref var df = ref runtime.Modal.DissolveFlags;
            df.ModalHasPreSavedVram = false;
            df.ModalDrawHudOnDismiss = false;
            df.ModalSuppressCursorOnDismiss = false;
            df.ModalPresentShakenOnDismiss = false;
            messageBox.OpenMessageBox(
                castError,
                PlayMessageBoxOptions.CastError(() => CompleteAfterSpellPickerClose(openedFromHudBar, null)));
            return;
        }

        CompleteAfterSpellPickerClose(openedFromHudBar, onDeferredActorClick);
    }

    private void CompleteAfterSpellPickerClose(bool openedFromHudBar, Func<Vec2i, bool>? onDeferredActorClick)
    {
        var render = renderHelper.RenderHub;
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;

        if (openedFromHudBar)
        {
            runtime.Core.Selection.PendingPickerFromHudBar = false;
            sim.Motor.SetLevitateActive(sim.Motor.IsLevitating);
        }

        FlushPendingPickerClockTick();

        var camTile = new Vec2i(sim.Motor.CameraPosition.X >> 7, sim.Motor.CameraPosition.Y >> 7);

        if (openedFromHudBar)
        {
            LevelPlayFrameRunner.StepWeaponAnimationFrame(session, sim, render, runtime);
            render.HudRenderer.DrawFirstPersonOverlay(bufs.DrawPage);
            render.HudRenderer.DrawHudMessage(bufs.DrawPage);
        }

        render.HudRenderer.DrawPostMenuOverlays(bufs.DrawPage, camTile, true, !sim.ClockAndRest.IsResting);

        if (openedFromHudBar)
            sim.Motor.Messages.StepTimers(camTile);
        else
            sim.Motor.Messages.StepLevelAndEffectTimers(camTile);

        if (!renderHelper.MenuHost.IsModernUiActive && runtime.Core.LatchedInput.PendingActorClickPos is { } deferredClick)
        {
            runtime.Core.LatchedInput.PendingActorClickPos = null;
            onDeferredActorClick?.Invoke(deferredClick);
        }

        var viewShake = renderHelper.ResolvePresentViewShake();
        TryRedrawDirtyHudInterface(framebuffer, bufs.DrawPage, viewShake);

        LevelPlayWorldLookup.ClearRow146(bufs.DrawPage);

        ref readonly var mc = ref runtime.Modal.ModalCursor;

        if (!runtime.Core.CursorFrame.LastTickSuppressViewportCursor
            && mc.ModalOpenCursorPos.Y < LevelClassicHudRenderer.HudTopY)
            render.HudRenderer.DrawCursorOverlay(bufs.DrawPage, mc.ModalOpenCursorPos, mc.ModalOpenCursorRegion);

        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, viewShake);
        render.ModernRenderer?.CommitPresentedSnapshot();

        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;

        if (openedFromHudBar && !renderHelper.MenuHost.IsModernUiActive)
            render.Input.LatchHudPickerReturnLeftButton();
    }

    private void TryRedrawDirtyHudInterface(ClassicFramebuffer framebuffer, ClassicFramebuffer drawPage, int viewShake)
    {
        var lowHpInterfaceRedraw = sim.Combat.LowHpRedrawSerial != runtime.Core.Timing.LastLowHpRedrawSerial;
        runtime.Core.Timing.LastLowHpRedrawSerial = sim.Combat.LowHpRedrawSerial;
        var hudInterfaceRedraw = lowHpInterfaceRedraw
            || session.Player.Hud.HudPortraitDirtySerial != runtime.Core.Timing.LastTickStartHudDirtySerial;

        if (!hudInterfaceRedraw)
            return;

        var render = renderHelper.RenderHub;
        runtime.Core.CursorSave.ActiveClipBottom = ClassicFramebuffer.Height;
        render.HudRenderer.FreezePortraitRecovery = false;
        render.HudRenderer.DrawHudPanelAndBars(framebuffer);
        render.HudRenderer.FreezePortraitRecovery = sim.ClockAndRest.IsResting;
        render.SkyRenderer.ResetWeatherDrops();

        if (viewShake != 0)
            LevelClassic3DRenderer.PresentViewWithShake(drawPage, framebuffer, 0);
    }

    private int PollListSelection(int count, bool requireDoubleClick)
    {
        if (count <= 0)
            return -1;

        var menuHost = renderHelper.MenuHost;
        var controls = menuHost.Controls;
        var mouse = menuHost.Mouse;
        var layout = renderHelper.ModalRenderer.Hits.ListLayout;
        var vis = Math.Max(1, layout.VisibleRows);
        var maxScroll = Math.Max(0, count - vis);
        ref var sel = ref runtime.Core.Selection;

        ApplyListKeyNavigation(controls, count, vis, ref sel);
        var mouseChosen = menuHost.CanAcceptRawClick
            ? PollListMouse(mouse, in layout, count, vis, requireDoubleClick, ref sel)
            : int.MinValue;

        if (mouseChosen != int.MinValue)
            return mouseChosen;

        sel.ListScroll = Math.Clamp(sel.ListScroll, 0, maxScroll);
        sel.ListSelected = Math.Clamp(sel.ListSelected, 0, count - 1);
        return controls.MenuConfirm.WasPressed || controls.MenuAdvance.WasPressed ? sel.ListSelected : -1;
    }

    private static void ApplyListKeyNavigation(
        AppControls controls,
        int count,
        int vis,
        ref PlayModalSelectionState sel)
    {
        var keyMoved = false;
        var stepY = controls.MenuNavigate.DigitalStep.Y;
        var pageStep = controls.MenuPage.DigitalStep;

        if (stepY < 0 && sel.ListSelected > 0)
        {
            sel.ListSelected--;
            keyMoved = true;
        }
        else if (stepY > 0 && sel.ListSelected + 1 < count)
        {
            sel.ListSelected++;
            keyMoved = true;
        }
        else if (pageStep < 0)
        {
            sel.ListSelected = Math.Max(0, sel.ListSelected - Math.Max(1, vis - 1));
            keyMoved = true;
        }
        else if (pageStep > 0)
        {
            sel.ListSelected = Math.Min(count - 1, sel.ListSelected + Math.Max(1, vis - 1));
            keyMoved = true;
        }
        else if (controls.MenuHome.WasPressed)
        {
            sel.ListSelected = 0;
            keyMoved = true;
        }
        else if (controls.MenuEnd.WasPressed)
        {
            sel.ListSelected = count - 1;
            keyMoved = true;
        }

        if (!keyMoved)
            return;

        if (sel.ListSelected < sel.ListScroll)
            sel.ListScroll = sel.ListSelected;
        else if (sel.ListSelected >= sel.ListScroll + vis)
            sel.ListScroll = sel.ListSelected - vis + 1;
    }

    private int PollListMouse(
        RootMouse mouse,
        in ArenaListWindowLayout layout,
        int count,
        int vis,
        bool requireDoubleClick,
        ref PlayModalSelectionState sel)
    {
        var cursor = renderHelper.RenderHub.Input.CursorPosition;

        if (mouse.IsMainPressed())
        {
            if (AppMenuHost.ContainsInclusive(layout.UpRect, cursor))
            {
                sel.ArrowRepeatCountdown = 2;
                StepListSelectionUp(ref sel);
                return -1;
            }

            if (AppMenuHost.ContainsInclusive(layout.DownRect, cursor))
            {
                sel.ArrowRepeatCountdown = 2;
                StepListSelectionDown(count, vis, ref sel);
                return -1;
            }

            sel.ArrowRepeatCountdown = 0;

            if (AppUiToolkit.TryHandleScrollbarClick(layout, cursor, count, ref sel.ListScroll))
            {
                sel.ListSelected = Math.Clamp(sel.ListSelected, sel.ListScroll, Math.Min(count - 1, sel.ListScroll + vis - 1));
                return -1;
            }

            var row = layout.HitTestRow(cursor);

            if (row >= 0 && sel.ListScroll + row < count)
            {
                var clickedIdx = sel.ListScroll + row;

                if (requireDoubleClick && clickedIdx != sel.ListSelected)
                {
                    sel.ListSelected = clickedIdx;
                    return -1;
                }

                return clickedIdx;
            }

            return int.MinValue;
        }

        if (!mouse.IsMainDown())
        {
            sel.ArrowRepeatCountdown = 0;
            return int.MinValue;
        }

        if (AppMenuHost.ContainsInclusive(layout.UpRect, cursor))
        {
            if (sel.ArrowRepeatCountdown > 1)
            {
                sel.ArrowRepeatCountdown--;
                return -1;
            }

            sel.ArrowRepeatCountdown = 2;
            StepListSelectionUp(ref sel);
            return -1;
        }

        if (AppMenuHost.ContainsInclusive(layout.DownRect, cursor))
        {
            if (sel.ArrowRepeatCountdown > 1)
            {
                sel.ArrowRepeatCountdown--;
                return -1;
            }

            sel.ArrowRepeatCountdown = 2;
            StepListSelectionDown(count, vis, ref sel);
            return -1;
        }

        if (AppMenuHost.ContainsInclusive(layout.ScrollbarRect, cursor))
        {
            if (AppUiToolkit.TryHandleScrollbarClick(layout, cursor, count, ref sel.ListScroll))
                sel.ListSelected = Math.Clamp(sel.ListSelected, sel.ListScroll, Math.Min(count - 1, sel.ListScroll + vis - 1));
        }

        return int.MinValue;
    }

    private static void StepListSelectionUp(ref PlayModalSelectionState sel)
    {
        if (sel.ListSelected <= 0)
            return;

        sel.ListSelected--;

        if (sel.ListSelected < sel.ListScroll)
            sel.ListScroll = sel.ListSelected;
    }

    private static void StepListSelectionDown(int count, int vis, ref PlayModalSelectionState sel)
    {
        if (sel.ListSelected >= count - 1)
            return;

        sel.ListSelected++;

        if (sel.ListSelected >= sel.ListScroll + vis && sel.ListScroll + vis < count)
            sel.ListScroll++;
    }
}
