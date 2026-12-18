namespace ArenaRE;

/// <summary>Drives the interactive <c>SPELLMKR.IMG</c> Spellmaker canvas, forms, name entry, and purchase confirmation.</summary>
[Level]
public class LevelShopSpellmakerController(
    AppArenaContent content,
    AppAudio audio,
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

        runtime.Flags.LingeringHaggleButtonsImg = null;
        runtime.Flags.VisitedSpellmaker = true;
        spellmakerTransitions.StartSpellmakerEnter(() => runtime.Data.Nav.ActiveOverlay = ShopOverlayKind.Spellmaker);
    }

    /// <summary>Dispatches input for the active Spellmaker canvas or sub-overlay.</summary>
    public void UpdateSpellmakerOverlay()
    {
        switch (runtime.Submodals.SpellmakerEditor.SubOverlay)
        {
            case SpellmakerSubOverlayKind.MessageBox:
                UpdateMessageBox();
                return;

            case SpellmakerSubOverlayKind.EffectsActionMenu:
                picker.UpdateActionMenu();
                return;

            case SpellmakerSubOverlayKind.PickerList:
                picker.UpdatePickerList();
                return;

            case SpellmakerSubOverlayKind.EffectForm:
                UpdateEffectForm();
                return;

            default:
                UpdateCanvas();
                return;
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
        {
            picker.HandleEffectsButton();
            return;
        }

        if (keyboard.IsKeyPressed(Keys.T) || (clicked && AppMenuHost.ContainsInclusive(ShopServiceLayout.SmTargetRect, cursorPos)))
        {
            picker.OpenTargetPicker();
            return;
        }

        if (keyboard.IsKeyPressed(Keys.L) || (clicked && AppMenuHost.ContainsInclusive(ShopServiceLayout.SmElementRect, cursorPos)))
        {
            if (!spellmaker.IsElementRequired())
                runtime.Submodals.SpellmakerLists.StatusLine = "Current effects do not take an element.";
            else picker.OpenElementPicker();

            return;
        }

        if (keyboard.IsKeyPressed(Keys.N) || (clicked && AppMenuHost.ContainsInclusive(ShopServiceLayout.SmNameRect, cursorPos)))
        {
            runtime.Submodals.SpellmakerEditor.EditingName = true;
            runtime.Submodals.SpellmakerLists.StatusLine = "Type custom spell name (Enter to confirm).";
            return;
        }

        if (keyboard.IsKeyPressed(Keys.C) || (clicked && AppMenuHost.ContainsInclusive(ShopServiceLayout.SmClearRect, cursorPos)))
        {
            spellmaker.ResetDraft();
            runtime.Data.InputBuffer.Clear();
            runtime.Submodals.SpellmakerLists.StatusLine = "Spell draft cleared.";
            audio.PlaySfx("CLICKS.VOC", 0.7f, 0f);
            return;
        }

        if (keyboard.IsKeyPressed(Keys.B) || (clicked && AppMenuHost.ContainsInclusive(ShopServiceLayout.SmBuyRect, cursorPos)))
        {
            HandleBuySpellButton();
            return;
        }

        if (clicked && AppMenuHost.ContainsInclusive(ShopServiceLayout.SmExitRect, cursorPos))
            ExitSpellmaker();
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

        if (canClick && mouse.IsMainPressed())
            HandleEffectFormMouseClick(form, ref sm);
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
        {
            if (spellmaker.StepFormControl(sm.FormSlotIndex, sm.FormSelectedControl, +1))
                audio.PlaySfx("CLICKS.VOC", 0.55f, 0f);
        }
        else if (navStep.X < 0 || adjustStep < 0)
        {
            if (spellmaker.StepFormControl(sm.FormSlotIndex, sm.FormSelectedControl, -1))
                audio.PlaySfx("CLICKS.VOC", 0.55f, 0f);
        }
        else if (controls.MenuAdvance.WasPressed && form.Controls[sm.FormSelectedControl].IsCheckbox)
        {
            if (spellmaker.StepFormControl(sm.FormSlotIndex, sm.FormSelectedControl, +1))
                audio.PlaySfx("CLICKS.VOC", 0.55f, 0f);
        }
    }

    private void HandleEffectFormMouseClick(SpellmakerFormDescriptor form, ref ShopSpellmakerEditorState sm)
    {
        var cursorPos = runtime.Data.Nav.CursorPos;
        ref readonly var formHits = ref renderer.Hits.Form;

        if (AppMenuHost.ContainsInclusive(formHits.DoneRect, cursorPos))
        {
            CloseEffectForm();
            return;
        }

        var rects = formHits.ControlRects;
        var count = Math.Min(rects.Length, form.Controls.Count);

        for (var i = 0; i < count; i++)
        {
            if (!AppMenuHost.ContainsInclusive(rects[i], cursorPos))
                continue;

            sm.FormSelectedControl = i;
            var ctrl = form.Controls[i];
            var dir = ctrl.IsCheckbox ? 1 : (cursorPos.Y - formHits.Origin.Y <= ctrl.CtrlPos.Y + 5 ? +1 : -1);
            spellmaker.StepFormControl(sm.FormSlotIndex, i, dir);
            return;
        }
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
