namespace ArenaRE;

/// <summary>Drives the Loot Window, Spell Picker bar-list, and Use Item bar-list modal overlays.</summary>
[Level]
public class LevelPlayPickerModalController(
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper,
    LevelPlayLootInteraction lootInteraction,
    LevelPlayTransitionController transitions,
    LevelPlayPickerReturnPresenter pickerReturn,
    LevelPlayListSelectionPoller listPoller)
{
    private bool pendingClassicCancelRelease;

    /// <summary>Gets whether a classic modal cancel key or right-click is currently held awaiting release.</summary>
    public bool IsWaitingCancelRelease => pendingClassicCancelRelease;

    /// <summary>Gets the active floor/corpse loot pile when <see cref="ActivePlayModal.LootWindow"/> is open.</summary>
    public LootPileData? ModernGetActiveLootPile() => lootInteraction.TryGetActiveLootPile();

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
        pickerReturn.PresentAfterSpellPickerClose(known[knownIndex], null);
    }

    /// <summary>Uses inventory slot <paramref name="inventorySlot"/> directly from Modern Use Item Picker.</summary>
    public void ModernUseInventorySlot(int inventorySlot)
    {
        var outcome = sim.Magic.TryUseInventoryItem(inventorySlot);
        runtime.Core.Selection.Modal = ActivePlayModal.None;
        if (outcome == MagicUseItemOutcome.AlreadyUsedToday)
        {
            pickerReturn.PresentCharmAlreadyUsedBox(false);
            return;
        }

        pickerReturn.FlushPendingPickerClockTick();

        if (outcome == MagicUseItemOutcome.OghmaUsed)
            transitions.FadeToCharSheet(50, ClassicPaletteFade.DefaultFadeInSteps, 0);
    }

    /// <summary>Closes the active picker or loot modal back to live gameplay.</summary>
    public void ModernClose()
    {
        pendingClassicCancelRelease = false;
        runtime.Core.Selection.Modal = ActivePlayModal.None;
        pickerReturn.FlushPendingPickerClockTick();
    }

    /// <summary>Polls item selection and Escape/right-click closing on the floor Loot Window.</summary>
    public void UpdateLootModal()
    {
        var pile = lootInteraction.TryGetActiveLootPile();

        if (pile == null || pile.IsEmpty)
        {
            pendingClassicCancelRelease = false;
            runtime.Core.Selection.Modal = ActivePlayModal.None;
            return;
        }

        var menuHost = renderHelper.MenuHost;

        if (PollClassicCancelRelease(menuHost))
        {
            runtime.Core.Selection.Modal = ActivePlayModal.None;
            pickerReturn.RestorePreLootModalFrame();
            pickerReturn.FlushPendingPickerClockTick();
            return;
        }

        if (pendingClassicCancelRelease)
            return;

        var rowCount = (pile.Gold > 0 ? 1 : 0) + pile.Items.Count;
        var chosen = listPoller.PollListSelection(rowCount, requireDoubleClick: !menuHost.IsModernUiActive);

        if (chosen >= 0)
        {
            lootInteraction.CollectLootRow(pile, chosen);

            if (runtime.Core.Selection.Modal == ActivePlayModal.None)
            {
                pickerReturn.RestorePreLootModalFrame();
                pickerReturn.FlushPendingPickerClockTick();
            }
            else
            {
                runtime.Core.Selection.ListScroll = 0;
                runtime.Core.Selection.ListSelected = 0;
            }
        }
    }

    /// <summary>Polls known-spell selection and commits self-cast or armed targeted casts.</summary>
    public void UpdateSpellPickerModal(Func<Vec2i, bool> onDeferredActorClick)
    {
        var known = session.Player.Pack.KnownSpellIds;
        var menuHost = renderHelper.MenuHost;

        if (known.Count == 0 || PollClassicCancelRelease(menuHost))
        {
            pendingClassicCancelRelease = false;
            var openedFromHudBar = runtime.Core.Selection.PendingPickerFromHudBar;
            runtime.Core.Selection.Modal = ActivePlayModal.None;
            runtime.Core.Selection.PendingPickerFromHudBar = false;
            runtime.Core.LatchedInput.PendingActorClickPos = null;
            pickerReturn.FinishPickerCancelFrame(openedFromHudBar);
            return;
        }

        if (pendingClassicCancelRelease)
            return;

        var chosen = listPoller.PollListSelection(known.Count, requireDoubleClick: true);

        if ((uint)chosen >= (uint)known.Count)
            return;

        var sortedNames = new List<string>(known.Count);
        var sortedOrder = new List<int>(known.Count);
        LevelPlayPickerModalRenderer.BuildSortedSpellEntries(session, sortedNames, sortedOrder);
        var knownIdx = sortedOrder[chosen];
        session.Player.Hud.LastCastSpellSlot = knownIdx;
        sim.Magic.SelectedSpellId = known[knownIdx];
        runtime.Core.Selection.Modal = ActivePlayModal.None;
        pickerReturn.PresentAfterSpellPickerClose(known[knownIdx], onDeferredActorClick);
    }

    /// <summary>Polls usable potion/enchanted-item selection and triggers Oghma Infinium if used.</summary>
    public void UpdateUseItemModal()
    {
        var menuHost = renderHelper.MenuHost;

        if (PollClassicCancelRelease(menuHost))
        {
            var cancelFromHudBar = runtime.Core.Selection.PendingPickerFromHudBar;
            runtime.Core.Selection.Modal = ActivePlayModal.None;
            runtime.Core.Selection.PendingPickerFromHudBar = false;
            pickerReturn.FinishPickerCancelFrame(cancelFromHudBar);
            return;
        }

        if (pendingClassicCancelRelease)
            return;

        var slots = CollectUsableInventorySlots();
        var chosen = listPoller.PollListSelection(slots.Count, requireDoubleClick: true);

        if ((uint)chosen >= (uint)slots.Count)
            return;

        CommitSelectedUseItem(slots[chosen]);
    }

    private bool PollClassicCancelRelease(AppMenuHost menuHost)
    {
        var cancelPressed = menuHost.Controls.MenuCancel.WasPressed
            || (menuHost.CanAcceptRawClick && menuHost.Mouse.IsSecondaryPressed());

        if (menuHost.IsModernUiActive)
        {
            pendingClassicCancelRelease = false;
            return cancelPressed;
        }

        var cancelHeld = menuHost.Controls.MenuCancel.IsDown
            || (menuHost.Keyboard?.IsKeyDown(Keys.Escape) ?? false)
            || menuHost.Mouse.IsSecondaryDown();

        if (pendingClassicCancelRelease)
        {
            if (cancelHeld)
                return false;

            pendingClassicCancelRelease = false;
            return true;
        }

        if (!cancelPressed)
            return false;

        if (cancelHeld)
        {
            pendingClassicCancelRelease = true;
            return false;
        }

        return true;
    }

    private List<int> CollectUsableInventorySlots()
    {
        var slots = new List<int>();
        var inv = session.Player.Pack.Inventory;

        for (var i = 0; i < inv.Length; i++)
        {
            if (renderHelper.ModalRenderer.IsInventorySlotUsable(i))
                slots.Add(i);
        }

        return slots;
    }

    private void CommitSelectedUseItem(int inventorySlot)
    {
        var openedFromHudBar = runtime.Core.Selection.PendingPickerFromHudBar;
        var isOghma = session.Player.Pack.Inventory[inventorySlot].RawType == LevelMagicConstants.ArtifactOghmaInfinium;

        if (!isOghma)
            renderHelper.RenderHub.HudRenderer.DrawHudPanelAndBars(renderHelper.MenuHost.Screen);

        if (!openedFromHudBar)
            sim.Motor.Messages.StepHudMessageTimer();

        var outcome = sim.Magic.TryUseInventoryItem(inventorySlot);
        runtime.Core.Selection.Modal = ActivePlayModal.None;

        if (outcome == MagicUseItemOutcome.AlreadyUsedToday)
        {
            pickerReturn.PresentCharmAlreadyUsedBox(openedFromHudBar);
            return;
        }

        if (openedFromHudBar)
        {
            runtime.Core.Selection.PendingPickerFromHudBar = false;
            sim.Motor.SetLevitateActive(sim.Motor.IsLevitating);
        }

        pickerReturn.FlushPendingPickerClockTick();

        if (outcome == MagicUseItemOutcome.OghmaUsed)
        {
            transitions.FadeToCharSheet(50, ClassicPaletteFade.DefaultFadeInSteps, 0);
            return;
        }

        pickerReturn.PresentAfterUseItemPickerClose(openedFromHudBar);

        if (openedFromHudBar && !renderHelper.MenuHost.IsModernUiActive)
            renderHelper.RenderHub.Input.LatchHudPickerReturnLeftButton();
    }
}
