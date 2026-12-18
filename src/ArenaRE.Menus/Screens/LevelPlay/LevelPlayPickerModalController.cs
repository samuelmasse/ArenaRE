namespace ArenaRE;

/// <summary>Drives the Loot Window, Spell Picker bar-list, and Use Item bar-list modal overlays.</summary>
[Level]
public class LevelPlayPickerModalController(
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayLootHub loot,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper,
    LevelPlayLootInteraction lootInteraction,
    LevelPlayTransitionController transitions)
{
    /// <summary>Polls item selection and Escape/right-click closing on the floor Loot Window.</summary>
    public void UpdateLootModal()
    {
        var pile = loot.LootRegistry.TryGet(runtime.Core.Selection.ActiveLootIndex);

        if (pile == null || pile.IsEmpty)
        {
            runtime.Core.Selection.Modal = ActivePlayModal.None;
            return;
        }

        if (renderHelper.MenuHost.Keyboard.IsKeyPressed(Keys.Escape) || renderHelper.MenuHost.Mouse.IsSecondaryPressed())
        {
            runtime.Core.Selection.Modal = ActivePlayModal.None;
            return;
        }

        var rowCount = (pile.Gold > 0 ? 1 : 0) + pile.Items.Count;
        var chosen = PollListSelection(rowCount, requireDoubleClick: false);

        if (chosen >= 0)
            lootInteraction.CollectLootRow(pile, chosen);
    }

    /// <summary>Polls known-spell selection and commits self-cast or armed targeted casts.</summary>
    public void UpdateSpellPickerModal()
    {
        var known = session.Player.Pack.KnownSpellIds;

        if (renderHelper.MenuHost.Keyboard.IsKeyPressed(Keys.Escape)
            || renderHelper.MenuHost.Mouse.IsSecondaryPressed()
            || known.Count == 0)
        {
            runtime.Core.Selection.Modal = ActivePlayModal.None;
            return;
        }

        var chosen = PollListSelection(known.Count, requireDoubleClick: true);

        if ((uint)chosen >= (uint)known.Count)
            return;

        session.Player.Hud.LastCastSpellSlot = chosen;
        sim.Magic.SelectedSpellId = known[chosen];
        runtime.Core.Selection.Modal = ActivePlayModal.None;
        PresentAfterSpellPickerClose(known[chosen]);
    }

    /// <summary>Polls usable potion/enchanted-item selection and triggers Oghma Infinium if used.</summary>
    public void UpdateUseItemModal()
    {
        if (renderHelper.MenuHost.Keyboard.IsKeyPressed(Keys.Escape) || renderHelper.MenuHost.Mouse.IsSecondaryPressed())
        {
            runtime.Core.Selection.Modal = ActivePlayModal.None;
            return;
        }

        var slots = new List<int>();
        var inv = session.Player.Pack.Inventory;

        for (var i = 0; i < inv.Length; i++)
        {
            if (renderHelper.ModalRenderer.IsInventorySlotUsable(i))
                slots.Add(i);
        }

        var chosen = PollListSelection(slots.Count, requireDoubleClick: false);

        if ((uint)chosen >= (uint)slots.Count)
            return;

        var outcome = sim.Magic.TryUseInventoryItem(slots[chosen]);
        runtime.Core.Selection.Modal = ActivePlayModal.None;

        if (outcome == MagicUseItemOutcome.OghmaUsed)
            transitions.FadeToCharSheet(50, ClassicPaletteFade.DefaultFadeInSteps, 0);
    }

    private void PresentAfterSpellPickerClose(int spellId)
    {
        var render = renderHelper.RenderHub;
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;

        render.HudRenderer.RenderHud(
            bufs.DrawPage,
            render.Input.CursorPosition,
            true,
            render.Input.ActiveCursorRegion,
            HudRenderOptions.OverlaysOnly);
        LevelPlayWorldLookup.ClearRow146(bufs.DrawPage);

        render.HudRenderer.DrawHudPanelAndBars(framebuffer);
        sim.Magic.BeginTargetedPlayerCast(spellId);

        ref readonly var mc = ref runtime.Modal.ModalCursor;

        if (mc.ModalOpenCursorPos.Y < LevelClassicHudRenderer.HudTopY)
            render.HudRenderer.DrawCursorOverlay(bufs.DrawPage, mc.ModalOpenCursorPos, mc.ModalOpenCursorRegion);

        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, renderHelper.ResolvePresentViewShake());

        if (!sim.Magic.HasPendingCast)
            render.HudRenderer.DrawHudPanelAndBars(framebuffer);

        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;
        runtime.Core.CursorSave.ActiveClipBottom = ClassicFramebuffer.Height;
    }

    private int PollListSelection(int count, bool requireDoubleClick)
    {
        if (count <= 0)
            return -1;

        var keyboard = renderHelper.MenuHost.Keyboard;
        var mouse = renderHelper.MenuHost.Mouse;
        var layout = renderHelper.ModalRenderer.Hits.ListLayout;
        var vis = Math.Max(1, layout.VisibleRows);
        var maxScroll = Math.Max(0, count - vis);
        ref var sel = ref runtime.Core.Selection;

        ApplyListKeyNavigation(keyboard, count, vis, ref sel);
        var mouseChosen = PollListMouse(mouse, in layout, count, vis, requireDoubleClick, ref sel);

        if (mouseChosen != int.MinValue)
            return mouseChosen;

        sel.ListScroll = Math.Clamp(sel.ListScroll, 0, maxScroll);
        sel.ListSelected = Math.Clamp(sel.ListSelected, 0, count - 1);
        return keyboard.IsKeyPressed(Keys.Enter) || keyboard.IsKeyPressed(Keys.Space) ? sel.ListSelected : -1;
    }

    private static void ApplyListKeyNavigation(
        RootKeyboard keyboard,
        int count,
        int vis,
        ref PlayModalSelectionState sel)
    {
        var keyMoved = false;

        if (keyboard.IsKeyPressedRepeated(Keys.Up) && sel.ListSelected > 0)
        {
            sel.ListSelected--;
            keyMoved = true;
        }
        else if (keyboard.IsKeyPressedRepeated(Keys.Down) && sel.ListSelected + 1 < count)
        {
            sel.ListSelected++;
            keyMoved = true;
        }
        else if (keyboard.IsKeyPressedRepeated(Keys.PageUp))
        {
            sel.ListSelected = Math.Max(0, sel.ListSelected - Math.Max(1, vis - 1));
            keyMoved = true;
        }
        else if (keyboard.IsKeyPressedRepeated(Keys.PageDown))
        {
            sel.ListSelected = Math.Min(count - 1, sel.ListSelected + Math.Max(1, vis - 1));
            keyMoved = true;
        }
        else if (keyboard.IsKeyPressed(Keys.Home))
        {
            sel.ListSelected = 0;
            keyMoved = true;
        }
        else if (keyboard.IsKeyPressed(Keys.End))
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

        if (mouse.IsMainDown() && AppMenuHost.ContainsInclusive(layout.ScrollbarRect, cursor))
        {
            if (AppUiToolkit.TryHandleScrollbarClick(layout, cursor, count, ref sel.ListScroll))
                sel.ListSelected = Math.Clamp(sel.ListSelected, sel.ListScroll, Math.Min(count - 1, sel.ListScroll + vis - 1));
        }

        return int.MinValue;
    }
}
