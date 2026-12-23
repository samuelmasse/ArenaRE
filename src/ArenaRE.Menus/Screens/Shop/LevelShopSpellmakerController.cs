namespace ArenaRE;

/// <summary>Drives the interactive <c>SPELLMKR.IMG</c> Spellmaker canvas, forms, name entry, and purchase confirmation.</summary>
[Level]
public class LevelShopSpellmakerController(
    AppArenaContent content,
    AppMenuHost menuHost,
    WorldSpellmaker spellmaker,
    LevelShopServiceRenderer renderer,
    LevelShopRuntime runtime,
    LevelShopSpellmakerTransitions spellmakerTransitions,
    LevelShopSpellmakerPickerController picker)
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
        runtime.Submodals.SpellmakerLists.Reset();

        runtime.Flags.VisitedSpellmaker = true;
        spellmakerTransitions.StartSpellmakerEnter(() => runtime.Data.Nav.ActiveOverlay = ShopOverlayKind.Spellmaker);
    }

    /// <summary>Dispatches a Modern UI Spellmaker action code (0..8).</summary>
    public void ModernInvokeAction(int action)
    {
        ref var sm = ref runtime.Submodals.SpellmakerEditor;

        switch (action)
        {
            case 0: picker.HandleEffectsButton(); break;
            case 1: picker.OpenTargetPicker(); break;
            case 2:
                if (spellmaker.IsElementRequired()) picker.OpenElementPicker();
                else runtime.Submodals.SpellmakerLists.StatusLine = "Current effects do not take an element.";
                break;
            case 3:
                sm.EditingName = !sm.EditingName;

                if (!sm.EditingName) spellmaker.SetSpellName(runtime.Data.InputBuffer.ToString());
                else runtime.Submodals.SpellmakerLists.StatusLine = "Type custom spell name (Enter to confirm).";

                break;
            case 4:
                spellmaker.ResetDraft();
                runtime.Data.InputBuffer.Clear();
                runtime.Submodals.SpellmakerLists.StatusLine = "Spell draft cleared.";
                break;
            case 5: HandleBuySpellButton(); break;
            case 6: ExitSpellmaker(); break;
            case 7: CloseEffectForm(); break;
            case 8: CompleteMessageBoxDismiss(runtime.Submodals.SpellmakerLists.PendingBuyCommit); break;
        }
    }

    /// <summary>Opens an existing effect slot directly (or the add picker if empty) for Modern UI.</summary>
    public void ModernClickSlot(int slotIndex)
    {
        if (spellmaker.Draft.GetEffectId(slotIndex) == SpellmakerDraft.EmptySlot) picker.HandleEffectsButton();
        else picker.OpenEffectForm(slotIndex);
    }

    /// <summary>Steps a Spellmaker Effect Form parameter control for Modern UI.</summary>
    public void ModernStepFormControl(int controlIndex, int direction)
    {
        ref var sm = ref runtime.Submodals.SpellmakerEditor;
        sm.FormSelectedControl = controlIndex;
        spellmaker.StepFormControl(sm.FormSlotIndex, controlIndex, direction);
    }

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
        if (commit) spellmaker.SetSpellName(runtime.Data.InputBuffer.ToString());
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
            case SpellmakerSubOverlayKind.MessageBox: UpdateMessageBox(); break;
            case SpellmakerSubOverlayKind.EffectsActionMenu: picker.UpdateActionMenu(); break;
            case SpellmakerSubOverlayKind.ClearConfirmMenu: UpdateClearConfirmMenu(); break;
            case SpellmakerSubOverlayKind.PickerList: picker.UpdatePickerList(); break;
            case SpellmakerSubOverlayKind.EffectForm: UpdateEffectForm(); break;
            default: UpdateCanvas(); break;
        }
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
            },
            hideCursor: true);
    }

    private void UpdateCanvas()
    {
        if (runtime.Submodals.SpellmakerEditor.EditingName && !UpdateSpellNameEdit())
            return;

        runtime.Submodals.SpellmakerLists.NameEditExitHideCursor = false;

        var controls = menuHost.Controls;
        var keyboard = menuHost.Keyboard;
        var mouse = menuHost.Mouse;
        var canClick = menuHost.CanAcceptRawClick;

        if (controls.MenuCancel.WasPressed || (canClick && mouse.IsSecondaryPressed()))
        {
            ExitSpellmaker();
            return;
        }

        HandleCanvasButtons(keyboard, canClick && mouse.IsMainPressed(), runtime.Data.Nav.CursorPos);
    }

    private bool UpdateSpellNameEdit()
    {
        var keyboard = menuHost.Keyboard;
        var inputBuffer = runtime.Data.InputBuffer;
        ref var sm = ref runtime.Submodals.SpellmakerEditor;
        ShopInputHelper.PollSpellNameTextEntry(keyboard, inputBuffer, spellmaker);

        if (keyboard.IsKeyPressed(Keys.Enter)
            || keyboard.IsKeyPressed(Keys.KeypadEnter)
            || keyboard.IsKeyPressed(Keys.Escape))
        {
            sm.EditingName = false;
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
            sm.NameDrawnAtEditY = true;
            spellmaker.SetSpellName(inputBuffer.ToString());
            return true;
        }

        return false;
    }

    private void HandleCanvasButtons(RootKeyboard keyboard, bool clicked, Vec2i cursorPos)
    {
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
            else OpenClearConfirmMenu();
        }
        else if (keyboard.IsKeyPressed(Keys.B) || (clicked && AppMenuHost.ContainsInclusive(ShopServiceLayout.SmBuyRect, cursorPos)))
            ModernInvokeAction(5);
        else if (clicked && AppMenuHost.ContainsInclusive(ShopServiceLayout.SmExitRect, cursorPos))
            ModernInvokeAction(6);
    }

    private void OpenClearConfirmMenu()
    {
        runtime.Data.Nav.StackedMenuOpenCursor = runtime.Data.Nav.CursorPos;
        runtime.Submodals.SpellmakerEditor.SubOverlay = SpellmakerSubOverlayKind.ClearConfirmMenu;
    }

    private void UpdateClearConfirmMenu()
    {
        if (menuHost.Controls.MenuCancel.WasPressed || (menuHost.CanAcceptRawClick && menuHost.Mouse.IsSecondaryPressed()))
        {
            spellmakerTransitions.StartSpellmakerActionMenuDissolveOut(
                () => runtime.Submodals.SpellmakerEditor.SubOverlay = SpellmakerSubOverlayKind.None);
            return;
        }

        var chosen = ShopInputHelper.PollStackedMenuSelection(
            menuHost,
            renderer.Hits.MenuRects,
            runtime.Data.Nav.CursorPos,
            runtime.Data.Nav.StackedMenuOpenCursor,
            2);

        if (chosen < 0)
        {
            var kb = menuHost.Keyboard;

            if (kb.IsKeyPressed(Keys.Y))
                chosen = 0;
            else if (kb.IsKeyPressed(Keys.N))
                chosen = 1;
        }

        if (chosen < 0 || chosen >= 2)
            return;

        var confirmed = chosen == 0;
        spellmakerTransitions.StartSpellmakerActionMenuDissolveOut(() => CompleteClearConfirm(confirmed));
    }

    private void CompleteClearConfirm(bool confirmed)
    {
        runtime.Submodals.SpellmakerEditor.SubOverlay = SpellmakerSubOverlayKind.None;

        if (!confirmed)
            return;

        spellmakerTransitions.HoldSpellmakerPaletteRefresh(
            () =>
            {
                spellmaker.ResetDraft();
                runtime.Data.InputBuffer.Clear();
                runtime.Submodals.SpellmakerEditor.NameDrawnAtEditY = false;
                runtime.Submodals.SpellmakerLists.StatusLine = "Spell draft cleared.";
            },
            hideCursor: true);
    }

    private void BeginNameEdit()
    {
        runtime.Submodals.SpellmakerEditor.EditingName = true;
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

    private void UpdateEffectForm()
    {
        ref var sm = ref runtime.Submodals.SpellmakerEditor;

        if (sm.FormSlotIndex < 0 || sm.FormSlotIndex >= SpellmakerDraft.MaxEffectSlots)
        {
            sm.SubOverlay = SpellmakerSubOverlayKind.None;
            return;
        }

        var controls = menuHost.Controls;
        var mouse = menuHost.Mouse;
        var canClick = menuHost.CanAcceptRawClick;

        if (controls.MenuCancel.WasPressed || controls.MenuConfirm.WasPressed || (canClick && mouse.IsSecondaryPressed()))
        {
            CloseEffectForm();
            return;
        }

        var form = spellmaker.GetSlotFormDescriptor(sm.FormSlotIndex);
        HandleEffectFormKeyboard(controls, form, ref sm);

        var isEdgePress = mouse.IsMainPressed();
        var isHeldRepeat = !menuHost.IsModernUiActive && mouse.IsMainDown();

        if (canClick && (isEdgePress || isHeldRepeat))
            HandleEffectFormMouseClick(form, ref sm, isEdgePress);
    }

    private void HandleEffectFormKeyboard(AppControls controls, SpellmakerFormDescriptor form, ref ShopSpellmakerEditorState sm)
    {
        var ctrlCount = form.Controls.Count;

        if (ctrlCount <= 0)
            return;

        var navStep = controls.MenuNavigate.DigitalStep;
        var adjustStep = controls.MenuAdjust.DigitalStep;

        if (navStep.Y < 0)
            sm.FormSelectedControl = (sm.FormSelectedControl + ctrlCount - 1) % ctrlCount;
        else if (navStep.Y > 0)
            sm.FormSelectedControl = (sm.FormSelectedControl + 1) % ctrlCount;
        else if (navStep.X > 0 || adjustStep > 0)
            spellmaker.StepFormControl(sm.FormSlotIndex, sm.FormSelectedControl, +1);
        else if (navStep.X < 0 || adjustStep < 0)
            spellmaker.StepFormControl(sm.FormSlotIndex, sm.FormSelectedControl, -1);
        else if (controls.MenuAdvance.WasPressed && form.Controls[sm.FormSelectedControl].IsCheckbox)
            spellmaker.StepFormControl(sm.FormSlotIndex, sm.FormSelectedControl, +1);
    }

    private void HandleEffectFormMouseClick(SpellmakerFormDescriptor form, ref ShopSpellmakerEditorState sm, bool isEdgePress)
    {
        var cursorPos = runtime.Data.Nav.CursorPos;
        ref readonly var formHits = ref renderer.Hits.Form;

        if (AppMenuHost.ContainsInclusive(formHits.DoneRect, cursorPos))
        {
            if (isEdgePress)
                CloseEffectForm();

            return;
        }

        var rects = formHits.ControlRects;
        var count = Math.Min(rects.Length, form.Controls.Count);

        for (var i = 0; i < count; i++)
        {
            if (!AppMenuHost.ContainsInclusive(rects[i], cursorPos))
                continue;

            var ctrl = form.Controls[i];

            if (ctrl.IsCheckbox && !isEdgePress)
                return;

            sm.FormSelectedControl = i;
            var dir = ctrl.IsCheckbox ? 1 : (cursorPos.Y - formHits.Origin.Y <= ctrl.CtrlPos.Y + 5 ? +1 : -1);
            var slotIdx = sm.FormSlotIndex;
            var ctrlIdx = i;
            spellmakerTransitions.HoldEffectFormDebounce(() => spellmaker.StepFormControl(slotIdx, ctrlIdx, dir));
            return;
        }

        if (isEdgePress)
            spellmakerTransitions.HoldEffectFormDebounce(null);
    }

    private void CloseEffectForm()
    {
        spellmakerTransitions.HoldSpellmakerPaletteRefresh(
            () =>
            {
                ref var sm = ref runtime.Submodals.SpellmakerEditor;
                spellmaker.EvaluateSlotEffectCost(sm.FormSlotIndex);
                spellmaker.UpdateElementRequirement();
                sm.NameDrawnAtEditY = false;
                runtime.Submodals.SpellmakerLists.StatusLine = $"Configured {spellmaker.FormatEffectName(sm.FormSlotIndex)}.";
                sm.SubOverlay = SpellmakerSubOverlayKind.None;
            },
            hideCursor: false);
    }
}
