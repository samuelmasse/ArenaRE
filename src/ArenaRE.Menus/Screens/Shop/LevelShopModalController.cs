namespace ArenaRE;

/// <summary>Polls stacked menu, list window, numeric prompt, Yes/No, message-box, and spell-preview overlays.</summary>
[Level]
public class LevelShopModalController(
    AppMenuHost menuHost,
    LevelShopServiceRenderer renderer,
    LevelShopMenuListBuilder menuListBuilder,
    LevelShopRuntime runtime,
    LevelShopTransitions transitions,
    LevelShopTradeDispatcher trade,
    LevelShopCivicDispatcher civic)
{
    /// <summary>Polls the active Mages Guild standard spell preview screen.</summary>
    public void UpdateSpellPreviewOverlay() => trade.UpdateSpellPreviewOverlay();

    /// <summary>Returns whether <paramref name="pos"/> lies on the active list's scroll arrows or scrollbar track.</summary>
    public bool IsPointOnListScrollControl(Vec2i pos)
    {
        ref readonly var layout = ref renderer.Hits.ListLayout;
        return AppMenuHost.ContainsInclusive(layout.UpRect, pos)
            || AppMenuHost.ContainsInclusive(layout.DownRect, pos)
            || AppMenuHost.ContainsInclusive(layout.ScrollbarRect, pos);
    }

    /// <summary>Executes menu option <paramref name="index"/> immediately for Modern UI.</summary>
    public void ModernSelectMenuOption(int index)
    {
        var (_, options) = menuListBuilder.BuildCurrentMenu();

        if ((uint)index >= (uint)options.Count)
            return;

        menuHost.Dissolve.Cancel();
        ExecuteMenuAction(ShopContextSeedRules.StripColorCodes(options[index]));
    }

    /// <summary>Steps back from a submenu or exits the shop to the level for Modern UI.</summary>
    public void ModernBackFromMenu()
    {
        menuHost.Dissolve.Cancel();

        if (runtime.Data.Nav.ActiveMenuPage != ShopMenuPage.Root)
            runtime.Data.Nav.ActiveMenuPage = ShopMenuPage.Root;
        else transitions.ExitShopToLevel();
    }

    /// <summary>Activates list row <paramref name="index"/> immediately for Modern UI.</summary>
    public void ModernSelectListItem(int index)
    {
        var (_, _, items) = menuListBuilder.BuildActiveListData();

        if ((uint)index >= (uint)items.Count)
            return;

        if (!trade.TryExecuteListSelection(runtime.Data.Nav.ActiveListPurpose, index))
            civic.ExecuteListSelection(runtime.Data.Nav.ActiveListPurpose, index);
    }

    /// <summary>Closes the active list overlay back to the shop menu for Modern UI.</summary>
    public void ModernCloseList()
    {
        ref var nav = ref runtime.Data.Nav;

        if (nav.ActiveListPurpose is ShopListPurpose.GuildBuySpells
            or ShopListPurpose.GuildBuyPotions
            or ShopListPurpose.GuildBuyMagicItems)
        {
            nav.ActiveMenuPage = ShopMenuPage.Root;
        }

        nav.ActiveOverlay = ShopOverlayKind.None;
    }

    /// <summary>Commits Yes (0), No (1), or optional third option (2) for Modern UI.</summary>
    public void ModernCommitYesNo(int choice)
    {
        ref readonly var yn = ref runtime.Submodals.YesNo;
        var purpose = yn.Purpose;
        runtime.Data.Nav.ActiveOverlay = ShopOverlayKind.None;

        if (!trade.TryCommitYesNoChoice(purpose, yn.PayloadIndex, choice))
            civic.CommitYesNoChoice(purpose, yn.PayloadIndex, choice);

        if (purpose == ShopYesNoPurpose.InformantPaidChoice)
            CompleteEntryInformantIfPending();
    }

    /// <summary>Dismisses the active shop message box immediately for Modern UI.</summary>
    public void ModernDismissMessageBox()
    {
        menuHost.Dissolve.Cancel();
        var onDismiss = runtime.Submodals.MessageBox.OnDismiss;
        runtime.Submodals.MessageBox.OnDismiss = null;
        runtime.Submodals.MessageBox.Text = string.Empty;
        runtime.Data.Nav.ActiveOverlay = ShopOverlayKind.None;
        onDismiss?.Invoke();
    }

    /// <summary>Commits or cancels the active numeric input prompt for Modern UI.</summary>
    public void ModernResolveNumeric(bool commit)
    {
        if (commit)
        {
            if (runtime.Data.InputBuffer.Length == 0)
                runtime.Data.InputBuffer.Append('1');

            CommitNumericInput();
            return;
        }

        runtime.Data.Nav.ActiveOverlay = ShopOverlayKind.None;

        if (runtime.Submodals.Numeric.Purpose == ShopNumericPromptPurpose.GuildPotionQuantity)
            runtime.Data.Nav.ActiveMenuPage = ShopMenuPage.Root;
    }

    /// <summary>Buys or backs out of the Mages Guild spell preview for Modern UI.</summary>
    public void ModernResolveSpellPreview(bool buy)
    {
        if (buy)
            trade.ModernSpellPreviewBuy();
        else trade.ModernSpellPreviewBack();
    }

    /// <summary>Polls the stacked building service menu overlay.</summary>
    public void UpdateMenuOverlay()
    {
        var controls = menuHost.Controls;
        var canClick = menuHost.CanAcceptRawClick;
        ref readonly var nav = ref runtime.Data.Nav;

        if (controls.MenuCancel.WasPressed || (canClick && menuHost.Mouse.IsSecondaryPressed()))
        {
            if (nav.ActiveMenuPage != ShopMenuPage.Root)
            {
                transitions.DissolveCurrentOverlayOut(() => runtime.Data.Nav.ActiveMenuPage = ShopMenuPage.Root);
                return;
            }

            CaptureStackedMenuExitCursor(renderer.Hits.MenuRects.Length);
            transitions.DissolveCurrentOverlayOut(transitions.ExitShopToLevel);
            return;
        }

        var (_, options) = menuListBuilder.BuildCurrentMenu();
        var chosen = ShopInputHelper.PollStackedMenuSelection(
            menuHost,
            renderer.Hits.MenuRects,
            nav.CursorPos,
            nav.StackedMenuOpenCursor,
            options.Count);

        if (chosen < 0 || chosen >= options.Count)
            return;

        var chosenLabel = ShopContextSeedRules.StripColorCodes(options[chosen]);
        CaptureStackedMenuExitCursor(options.Count);

        transitions.DissolveCurrentOverlayOut(() => ExecuteMenuAction(chosenLabel));
    }

    /// <summary>Polls the active scrollable stock, inventory, room, drink, or cure list overlay.</summary>
    public void UpdateListOverlay()
    {
        var controls = menuHost.Controls;
        ref var nav = ref runtime.Data.Nav;

        if (controls.MenuCancel.WasPressed || (menuHost.CanAcceptRawClick && menuHost.Mouse.IsSecondaryPressed()))
        {
            if (nav.ActiveListPurpose is ShopListPurpose.GuildBuySpells
                or ShopListPurpose.GuildBuyPotions
                or ShopListPurpose.GuildBuyMagicItems
                or ShopListPurpose.StoreBuyWeapons
                or ShopListPurpose.StoreBuyArmor)
            {
                nav.ActiveMenuPage = ShopMenuPage.Root;
            }

            nav.ActiveOverlay = ShopOverlayKind.None;
            return;
        }

        var (_, _, items) = menuListBuilder.BuildActiveListData();
        var chosen = ShopInputHelper.PollListWindowSelection(
            menuHost,
            in renderer.Hits.ListLayout,
            nav.CursorPos,
            items.Count,
            ref nav.ListScroll,
            ref nav.ListSelected);

        if (chosen < 0 || chosen >= items.Count)
            return;

        if (!trade.TryExecuteListSelection(nav.ActiveListPurpose, chosen))
            civic.ExecuteListSelection(nav.ActiveListPurpose, chosen);
    }

    /// <summary>Polls the active numeric entry prompt overlay.</summary>
    public void UpdateNumericInputOverlay()
    {
        var keyboard = menuHost.Keyboard;
        var mouse = menuHost.Mouse;
        var canClick = menuHost.CanAcceptRawClick;
        var clicked = canClick && mouse.IsMainPressed();
        ref readonly var num = ref runtime.Submodals.Numeric;
        ref readonly var modalHits = ref renderer.Hits.Modals;
        var cursorPos = runtime.Data.Nav.CursorPos;

        if (keyboard.IsKeyPressed(Keys.Escape)
            || (canClick && mouse.IsSecondaryPressed())
            || (!num.IsDosMenuScrnPrompt && clicked && AppMenuHost.ContainsInclusive(modalHits.InputCancelRect, cursorPos)))
        {
            runtime.Data.Nav.ActiveOverlay = ShopOverlayKind.None;

            if (num.Purpose == ShopNumericPromptPurpose.GuildPotionQuantity)
                runtime.Data.Nav.ActiveMenuPage = ShopMenuPage.Root;

            return;
        }

        ShopInputHelper.PollNumericDigits(keyboard, runtime.Data.InputBuffer, num.MaxDigits);

        if (keyboard.IsKeyPressed(Keys.Enter)
            || keyboard.IsKeyPressed(Keys.KeypadEnter)
            || (!num.IsDosMenuScrnPrompt && clicked && AppMenuHost.ContainsInclusive(modalHits.InputConfirmRect, cursorPos)))
        {
            CommitNumericInput();
        }
    }

    /// <summary>Polls the active Yes/No (or 3-choice) confirmation modal.</summary>
    public void UpdateYesNoOverlay()
    {
        ref readonly var yn = ref runtime.Submodals.YesNo;
        var choice = PollYesNoChoice(in yn, in renderer.Hits.Modals, runtime.Data.Nav.CursorPos);

        if (choice < 0)
            return;

        var purpose = yn.Purpose;
        var payloadIndex = yn.PayloadIndex;

        if (purpose is ShopYesNoPurpose.AcceptTavernErrand
            or ShopYesNoPurpose.AcceptPalaceQuest
            or ShopYesNoPurpose.ConfirmSellEquipped)
        {
            transitions.DissolveCurrentOverlayOut(() =>
            {
                runtime.Data.Nav.ActiveOverlay = ShopOverlayKind.None;

                if (!trade.TryCommitYesNoChoice(purpose, payloadIndex, choice))
                    civic.CommitYesNoChoice(purpose, payloadIndex, choice);
            });
            return;
        }

        runtime.Data.Nav.ActiveOverlay = ShopOverlayKind.None;

        if (!trade.TryCommitYesNoChoice(purpose, payloadIndex, choice))
            civic.CommitYesNoChoice(purpose, payloadIndex, choice);

        if (purpose == ShopYesNoPurpose.InformantPaidChoice)
            CompleteEntryInformantIfPending();
    }

    /// <summary>Polls dismiss input for a centered shop marble message box.</summary>
    public void UpdateMessageBoxOverlay()
    {
        var controls = menuHost.Controls;
        var mouse = menuHost.Mouse;
        var mouseDismiss = menuHost.CanAcceptRawClick && (mouse.IsMainPressed() || mouse.IsSecondaryPressed());

        if (!controls.MenuAdvance.WasPressed
            && !controls.MenuConfirm.WasPressed
            && !controls.MenuCancel.WasPressed
            && !mouseDismiss)
        {
            return;
        }

        transitions.DissolveCurrentOverlayOut(() =>
        {
            var onDismiss = runtime.Submodals.MessageBox.OnDismiss;
            runtime.Submodals.MessageBox.OnDismiss = null;
            runtime.Submodals.MessageBox.Text = string.Empty;
            runtime.Data.Nav.ActiveOverlay = ShopOverlayKind.None;
            onDismiss?.Invoke();
        });
    }

    /// <summary>Polls click or key dismiss input for a bottom <c>MENUSCRN.IMG</c> strip message.</summary>
    public void UpdateStripMessageOverlay()
    {
        var controls = menuHost.Controls;
        var mouse = menuHost.Mouse;
        var mouseDismiss = menuHost.CanAcceptRawClick && (mouse.IsMainPressed() || mouse.IsSecondaryPressed());
        var keyDismiss = controls.MenuAdvance.WasPressed || controls.MenuConfirm.WasPressed || controls.MenuCancel.WasPressed;

        if (!mouseDismiss && !keyDismiss)
            return;

        var onDismiss = runtime.Submodals.MessageBox.OnDismiss;
        runtime.Submodals.MessageBox.OnDismiss = null;
        runtime.Submodals.MessageBox.Text = string.Empty;
        runtime.Data.Nav.ActiveOverlay = ShopOverlayKind.None;
        onDismiss?.Invoke();
    }

    private int PollYesNoChoice(in ShopYesNoPromptState yn, in ShopModalHits modalHits, Vec2i cursorPos)
    {
        var controls = menuHost.Controls;
        var keyboard = menuHost.Keyboard;
        var mouse = menuHost.Mouse;
        var canClick = menuHost.CanAcceptRawClick;
        var clicked = canClick && mouse.IsMainPressed();
        var secondary = canClick && mouse.IsSecondaryPressed();
        var clickYes = clicked && AppMenuHost.ContainsInclusive(modalHits.YesRect, cursorPos);
        var clickNo = clicked && AppMenuHost.ContainsInclusive(modalHits.NoRect, cursorPos);
        var clickThird = clicked && AppMenuHost.ContainsInclusive(modalHits.ThirdRect, cursorPos);

        if (yn.Purpose == ShopYesNoPurpose.RepairNewOrOld)
        {
            if (keyboard.IsKeyPressed(Keys.N) || controls.MenuConfirm.WasPressed || clickYes)
                return 0;

            if (keyboard.IsKeyPressed(Keys.O) || clickNo)
                return 1;

            if (keyboard.IsKeyPressed(Keys.C) || controls.MenuCancel.WasPressed || secondary || clickThird)
                return 2;

            return -1;
        }

        var isStackedQuest = yn.Purpose is ShopYesNoPurpose.AcceptTavernErrand
            or ShopYesNoPurpose.AcceptPalaceQuest
            or ShopYesNoPurpose.ConfirmSellEquipped;

        if (isStackedQuest && clicked && modalHits.YesRect.Size.X > 0 && modalHits.NoRect.Size.X > 0)
        {
            var bounded = ClassicUiBoxHelper.ClampOrWarpMenuCursor(
                cursorPos,
                runtime.Data.Nav.StackedMenuOpenCursor,
                modalHits.YesRect,
                modalHits.NoRect);
            return bounded.Y < modalHits.NoRect.Min.Y ? 0 : 1;
        }

        if (controls.MenuYes.WasPressed || controls.MenuConfirm.WasPressed || clickYes)
            return 0;

        if (controls.MenuNo.WasPressed || clickNo)
            return 1;

        var hitThirdKey = controls.MenuCloseLogbook.WasPressed || keyboard.IsKeyPressed(Keys.C) || controls.MenuCancel.WasPressed;

        if (!string.IsNullOrWhiteSpace(yn.ThirdLabel) && (hitThirdKey || secondary || clickThird))
            return 2;

        return controls.MenuCancel.WasPressed || secondary ? 1 : -1;
    }

    private void ExecuteMenuAction(string label)
    {
        if (label == "Exit")
        {
            transitions.ExitShopToLevel();
            return;
        }

        if (label == "Back")
        {
            runtime.Data.Nav.ActiveMenuPage = ShopMenuPage.Root;
            return;
        }

        if (label == "Main Quest Contact")
        {
            civic.RunMainQuestContact();
            return;
        }

        switch (runtime.Data.BuildingIdentity.ShopKind)
        {
            case ArenaShopKind.EquipmentStore:
                trade.ExecuteStoreMenuAction(label);
                break;

            case ArenaShopKind.MagesGuild:
                trade.ExecuteGuildMenuAction(label);
                break;

            case ArenaShopKind.Tavern:
                civic.ExecuteTavernMenuAction(label);
                break;

            case ArenaShopKind.Temple:
                civic.ExecuteTempleMenuAction(label);
                break;

            case ArenaShopKind.Palace:
                civic.ExecutePalaceMenuAction(label);
                break;
        }
    }

    private void CommitNumericInput()
    {
        var parsed = HaggleRules.ParseDosDecimal(runtime.Data.InputBuffer.ToString());
        runtime.Data.Nav.ActiveOverlay = ShopOverlayKind.None;
        ref readonly var num = ref runtime.Submodals.Numeric;

        if (!trade.TryCommitNumericInput(num.Purpose, num.TargetIndex, parsed))
            civic.CommitNumericInput(num.Purpose, num.TargetIndex, parsed);
    }

    private void CaptureStackedMenuExitCursor(int optionCount)
    {
        if (menuHost.IsModernUiActive)
            return;

        var rects = renderer.Hits.MenuRects;
        var count = Math.Min(rects.Length, optionCount);

        if (count <= 0)
            return;

        ref readonly var nav = ref runtime.Data.Nav;
        var bounded = ClassicUiBoxHelper.ClampOrWarpMenuCursor(
            nav.CursorPos,
            nav.StackedMenuOpenCursor,
            rects[0],
            rects[count - 1]);
        runtime.CaptureMenuExitCursor(bounded, nav.CursorPos);
    }

    private void CompleteEntryInformantIfPending()
    {
        var continuation = runtime.Data.HaggleFlow.OnEntryInformantComplete;
        runtime.Data.HaggleFlow.OnEntryInformantComplete = null;
        continuation?.Invoke();
    }
}
