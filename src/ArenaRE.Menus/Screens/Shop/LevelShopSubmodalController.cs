namespace ArenaRE;

/// <summary>Polls and commits shop numeric entry, Yes/No confirmation, message-box, and strip-message overlays.</summary>
[Level]
public class LevelShopSubmodalController(
    AppMenuHost menuHost,
    LevelShopServiceRenderer renderer,
    LevelShopRuntime runtime,
    LevelShopTransitions transitions,
    LevelShopTradeDispatcher trade,
    LevelShopCivicDispatcher civic)
{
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
            return PollRepairNewOrOldChoice(secondary, clickYes, clickNo, clickThird);

        var isStackedQuest = yn.Purpose is ShopYesNoPurpose.AcceptTavernErrand
            or ShopYesNoPurpose.AcceptPalaceQuest
            or ShopYesNoPurpose.ConfirmSellEquipped;

        if (isStackedQuest && clicked && modalHits.YesRect.Size.X > 0 && modalHits.NoRect.Size.X > 0)
        {
            var bounded = ClassicUiBoxHelper.ClampOrWarpMenuCursor(
                cursorPos, runtime.Data.Nav.StackedMenuOpenCursor, modalHits.YesRect, modalHits.NoRect);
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

    private int PollRepairNewOrOldChoice(bool secondary, bool clickYes, bool clickNo, bool clickThird)
    {
        var controls = menuHost.Controls;
        var keyboard = menuHost.Keyboard;

        if (keyboard.IsKeyPressed(Keys.N) || controls.MenuConfirm.WasPressed || clickYes)
            return 0;

        if (keyboard.IsKeyPressed(Keys.O) || clickNo)
            return 1;

        if (keyboard.IsKeyPressed(Keys.C) || controls.MenuCancel.WasPressed || secondary || clickThird)
            return 2;

        return -1;
    }

    private void CommitNumericInput()
    {
        var parsed = HaggleRules.ParseDosDecimal(runtime.Data.InputBuffer.ToString());
        runtime.Data.Nav.ActiveOverlay = ShopOverlayKind.None;
        ref readonly var num = ref runtime.Submodals.Numeric;

        if (!trade.TryCommitNumericInput(num.Purpose, num.TargetIndex, parsed))
            civic.CommitNumericInput(num.Purpose, num.TargetIndex, parsed);
    }

    private void CompleteEntryInformantIfPending()
    {
        var continuation = runtime.Data.HaggleFlow.OnEntryInformantComplete;
        runtime.Data.HaggleFlow.OnEntryInformantComplete = null;
        continuation?.Invoke();
    }
}
