namespace ArenaRE;

/// <summary>Drives the interactive <c>SPELLMKR.IMG</c> Spellmaker canvas, name entry, clear prompt, and purchase flow.</summary>
[Level]
public class LevelShopSpellmakerController(
    AppArenaContent content,
    AppMenuHost menuHost,
    WorldSpellmaker spellmaker,
    LevelShopRuntime runtime,
    LevelShopSpellmakerTransitions spellmakerTransitions,
    LevelShopSpellmakerPickerController picker,
    LevelShopSpellmakerFormController formController)
{
    /// <summary>Resets the Spellmaker draft and transitions into the <c>SPELLMKR.IMG</c> editor.</summary>
    public void EnterSpellmaker()
    {
        spellmaker.ResetDraft();
        runtime.Data.InputBuffer.Clear();
        ref var sm = ref runtime.Submodals.SpellmakerEditor;
        sm.SubOverlay = SpellmakerSubOverlayKind.None;
        sm.PickerPurpose = SpellmakerPickerPurpose.None;
        sm.PendingEffectId = -1;
        sm.FormSlotIndex = -1;
        sm.FormSelectedControl = 0;
        sm.EditingName = false;
        sm.NameDrawnAtEditY = false;
        sm.ClearConfirmTextColor = 0xA0;
        runtime.Submodals.SpellmakerLists.Reset();

        runtime.Flags.VisitedSpellmaker = true;
        spellmakerTransitions.StartSpellmakerEnter(() => runtime.Data.Nav.ActiveOverlay = ShopOverlayKind.Spellmaker);
    }

    /// <summary>Dispatches a Modern UI Spellmaker action code (0..8).</summary>
    public void ModernInvokeAction(int action)
    {
        switch (action)
        {
            case 0:
                picker.HandleEffectsButton();
                break;
            case 1:
                picker.OpenTargetPicker();
                break;
            case 2:
                if (spellmaker.IsElementRequired())
                    picker.OpenElementPicker();
                else runtime.Submodals.SpellmakerLists.StatusLine = "Current effects do not take an element.";
                break;
            case 3:
                ToggleNameEdit();
                break;
            case 4:
                spellmaker.ResetDraft();
                runtime.Data.InputBuffer.Clear();
                runtime.Submodals.SpellmakerLists.StatusLine = "Spell draft cleared.";
                break;
            case 5:
                HandleBuySpellButton();
                break;
            case 6:
                ExitSpellmaker();
                break;
            case 7:
                formController.CloseEffectForm();
                break;
            case 8:
                CompleteMessageBoxDismiss(runtime.Submodals.SpellmakerLists.PendingBuyCommit);
                break;
        }
    }

    /// <summary>Opens an existing effect slot directly (or the add picker if empty) for Modern UI.</summary>
    public void ModernClickSlot(int slotIndex)
    {
        if (spellmaker.Draft.GetEffectId(slotIndex) == SpellmakerDraft.EmptySlot)
            picker.HandleEffectsButton();
        else picker.OpenEffectForm(slotIndex);
    }

    /// <summary>Steps a Spellmaker Effect Form parameter control for Modern UI.</summary>
    public void ModernStepFormControl(int controlIndex, int direction) =>
        formController.ModernStepFormControl(controlIndex, direction);

    /// <summary>Polls inline Spellmaker name entry while Modern UI owns the screen.</summary>
    public void ModernPollNameEdit() => UpdateSpellNameEdit();

    /// <summary>Updates the live Spellmaker draft name from Modern UI text input.</summary>
    public void ModernSetSpellName(string name)
    {
        runtime.Data.InputBuffer.Clear().Append(name);
        spellmaker.SetSpellName(name);
    }

    /// <summary>Commits or cancels inline Spellmaker name entry from Modern UI.</summary>
    public void ModernFinishNameEdit(bool commit)
    {
        runtime.Submodals.SpellmakerEditor.EditingName = false;
        runtime.Submodals.SpellmakerEditor.NameDrawnAtEditY = true;

        if (commit)
            spellmaker.SetSpellName(runtime.Data.InputBuffer.ToString());
    }

    /// <summary>Selects a Spellmaker Effects action submenu entry for Modern UI.</summary>
    public void ModernSelectActionMenu(int index) => picker.ModernSelectAction(index);

    /// <summary>Applies a Modern UI picker list row selection.</summary>
    public void ModernSelectPickerRow(int index) => picker.ModernSelectPickerRow(index);

    /// <summary>Cancels the active Spellmaker sub-overlay for Modern UI.</summary>
    public void ModernCancelSubOverlay() => picker.ModernCancelSubOverlay();

    /// <summary>Dispatches input for the active Spellmaker canvas or sub-overlay.</summary>
    public void UpdateSpellmakerOverlay()
    {
        switch (runtime.Submodals.SpellmakerEditor.SubOverlay)
        {
            case SpellmakerSubOverlayKind.MessageBox:
                UpdateMessageBox();
                break;
            case SpellmakerSubOverlayKind.EffectsActionMenu:
                picker.UpdateActionMenu();
                break;
            case SpellmakerSubOverlayKind.ClearConfirmMenu:
                formController.UpdateClearConfirmMenu();
                break;
            case SpellmakerSubOverlayKind.PickerList:
                picker.UpdatePickerList();
                break;
            case SpellmakerSubOverlayKind.EffectForm:
                formController.UpdateEffectForm();
                break;
            default:
                UpdateCanvas();
                break;
        }
    }

    private void ToggleNameEdit()
    {
        ref var sm = ref runtime.Submodals.SpellmakerEditor;
        sm.EditingName = !sm.EditingName;

        if (!sm.EditingName)
            spellmaker.SetSpellName(runtime.Data.InputBuffer.ToString());
        else runtime.Submodals.SpellmakerLists.StatusLine = "Type custom spell name (Enter to confirm).";
    }

    private void ExitSpellmaker()
    {
        spellmakerTransitions.StartSpellmakerExit(() =>
        {
            ref var sm = ref runtime.Submodals.SpellmakerEditor;
            sm.SubOverlay = SpellmakerSubOverlayKind.None;
            sm.EditingName = false;
            var lists = runtime.Submodals.SpellmakerLists;
            lists.MessageBoxText = string.Empty;
            lists.PendingBuyCommit = false;
            ref var nav = ref runtime.Data.Nav;
            nav.ActiveMenuPage = ShopMenuPage.Root;
            nav.ActiveOverlay = ShopOverlayKind.None;
        });
    }

    private void UpdateMessageBox()
    {
        var controls = menuHost.Controls;
        var mouse = menuHost.Mouse;
        var mouseDismiss = menuHost.CanAcceptRawClick && (mouse.IsMainPressed() || mouse.IsSecondaryPressed());

        if (!mouseDismiss
            && !controls.MenuAdvance.WasPressed
            && !controls.MenuConfirm.WasPressed
            && !controls.MenuCancel.WasPressed)
        {
            return;
        }

        var commitAfter = runtime.Submodals.SpellmakerLists.PendingBuyCommit;
        spellmakerTransitions.StartSpellmakerMessageDissolveOut(() => CompleteMessageBoxDismiss(commitAfter));
    }

    private void CompleteMessageBoxDismiss(bool commitAfter)
    {
        var lists = runtime.Submodals.SpellmakerLists;
        lists.MessageBoxText = string.Empty;
        runtime.Submodals.SpellmakerEditor.SubOverlay = SpellmakerSubOverlayKind.None;

        if (!commitAfter)
            return;

        spellmakerTransitions.HoldSpellmakerPaletteRefresh(
            () =>
            {
                spellmaker.CommitCraftedSpell();
                runtime.Data.InputBuffer.Clear();
                runtime.Submodals.SpellmakerLists.PendingBuyCommit = false;
                runtime.Submodals.SpellmakerEditor.NameDrawnAtEditY = false;
                runtime.Submodals.SpellmakerEditor.ClearConfirmTextColor = 0xA0;
            },
            hideCursor: true);
    }

    private void UpdateCanvas()
    {
        if (runtime.Submodals.SpellmakerEditor.EditingName && !UpdateSpellNameEdit())
            return;

        runtime.Submodals.SpellmakerLists.NameEditExitHideCursor = false;
        var controls = menuHost.Controls;
        var mouse = menuHost.Mouse;
        var canClick = menuHost.CanAcceptRawClick;

        if (controls.MenuCancel.WasPressed || (canClick && mouse.IsSecondaryPressed()))
        {
            ExitSpellmaker();
            return;
        }

        HandleCanvasButtons(canClick && mouse.IsMainPressed(), runtime.Data.Nav.CursorPos);
    }

    private bool UpdateSpellNameEdit()
    {
        var keyboard = menuHost.Keyboard;
        var inputBuffer = runtime.Data.InputBuffer;
        ref var sm = ref runtime.Submodals.SpellmakerEditor;
        sm.NameBlinkCounter = (sm.NameBlinkCounter + 1) & 0xFFFF;

        if ((sm.NameBlinkCounter & 7) == 0)
            sm.NameCursorVisible = !sm.NameCursorVisible;

        if (ShopInputHelper.PollSpellNameTextEntry(keyboard, inputBuffer, spellmaker))
            sm.NameCursorVisible = false;

        if (keyboard.IsKeyPressed(Keys.Enter)
            || keyboard.IsKeyPressed(Keys.KeypadEnter)
            || keyboard.IsKeyPressed(Keys.Escape))
        {
            sm.EditingName = false;
            sm.NameCursorVisible = false;
            sm.NameDrawnAtEditY = true;
            runtime.Submodals.SpellmakerLists.NameEditExitHideCursor = !menuHost.IsModernUiActive;
            spellmaker.SetSpellName(inputBuffer.ToString());
            return false;
        }

        if (menuHost.CanAcceptRawClick
            && menuHost.Mouse.IsMainPressed()
            && !AppMenuHost.ContainsInclusive(ShopServiceLayout.SmNameRect, runtime.Data.Nav.CursorPos))
        {
            sm.EditingName = false;
            sm.NameCursorVisible = false;
            sm.NameDrawnAtEditY = true;
            spellmaker.SetSpellName(inputBuffer.ToString());
            return true;
        }

        return false;
    }

    private void HandleCanvasButtons(bool clicked, Vec2i cursorPos)
    {
        var keyboard = menuHost.Keyboard;

        if (keyboard.IsKeyPressed(Keys.E) || (clicked && AppMenuHost.ContainsInclusive(ShopServiceLayout.SmEffectsRect, cursorPos)))
            ModernInvokeAction(0);
        else if (keyboard.IsKeyPressed(Keys.T) || (clicked && AppMenuHost.ContainsInclusive(ShopServiceLayout.SmTargetRect, cursorPos)))
            ModernInvokeAction(1);
        else if (keyboard.IsKeyPressed(Keys.L) || (clicked && AppMenuHost.ContainsInclusive(ShopServiceLayout.SmElementRect, cursorPos)))
            ModernInvokeAction(2);
        else if (keyboard.IsKeyPressed(Keys.N) || (clicked && AppMenuHost.ContainsInclusive(ShopServiceLayout.SmNameRect, cursorPos)))
            BeginNameEdit();
        else if (keyboard.IsKeyPressed(Keys.C) || (clicked && AppMenuHost.ContainsInclusive(ShopServiceLayout.SmClearRect, cursorPos)))
        {
            if (menuHost.IsModernUiActive)
                ModernInvokeAction(4);
            else formController.OpenClearConfirmMenu();
        }
        else if (keyboard.IsKeyPressed(Keys.B) || (clicked && AppMenuHost.ContainsInclusive(ShopServiceLayout.SmBuyRect, cursorPos)))
            ModernInvokeAction(5);
        else if (clicked && AppMenuHost.ContainsInclusive(ShopServiceLayout.SmExitRect, cursorPos))
            ModernInvokeAction(6);
    }

    private void BeginNameEdit()
    {
        ref var sm = ref runtime.Submodals.SpellmakerEditor;
        sm.EditingName = true;
        sm.NameDrawnAtEditY = true;
        sm.NameBlinkCounter = 3;
        sm.NameCursorVisible = false;
        sm.ClearConfirmTextColor = 0xA0;
        runtime.Submodals.SpellmakerLists.StatusLine = "Type custom spell name (Enter to confirm).";
    }

    private void HandleBuySpellButton()
    {
        spellmaker.SetSpellName(runtime.Data.InputBuffer.ToString().Trim());

        if (spellmaker.CanPurchaseSpell(out var reason, out _))
        {
            var inscribed = content.Catalog.Tables.Domains.WorldDomain.Spellmaker.Strings.Messages.Inscribed;
            spellmakerTransitions.StartSpellmakerMessageDissolveIn(pendingCommit: true, inscribed);
            return;
        }

        var message = string.IsNullOrWhiteSpace(reason) ? "Cannot purchase spell in its current state." : reason;
        spellmakerTransitions.StartSpellmakerMessageDissolveIn(pendingCommit: false, message);
    }
}
