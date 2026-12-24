namespace ArenaRE;

/// <summary>Handles interactive keyboard, mouse, and Modern UI input for Spellmaker effect parameter forms.</summary>
[Level]
public class LevelShopSpellmakerFormController(
    AppMenuHost menuHost,
    WorldSpellmaker spellmaker,
    LevelShopServiceRenderer renderer,
    LevelShopRuntime runtime,
    LevelShopSpellmakerTransitions spellmakerTransitions)
{
    /// <summary>Steps a Spellmaker Effect Form parameter control for Modern UI.</summary>
    public void ModernStepFormControl(int controlIndex, int direction)
    {
        ref var sm = ref runtime.Submodals.SpellmakerEditor;
        sm.FormSelectedControl = controlIndex;
        spellmaker.StepFormControl(sm.FormSlotIndex, controlIndex, direction);
    }

    /// <summary>Polls keyboard and pointer controls on the active Spellmaker effect parameter form.</summary>
    public void UpdateEffectForm()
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
        HandleEffectFormKeyboard(form, ref sm);

        var isEdgePress = mouse.IsMainPressed();
        var isHeldRepeat = !menuHost.IsModernUiActive && mouse.IsMainDown();

        if (canClick && (isEdgePress || isHeldRepeat))
            HandleEffectFormMouseClick(form, ref sm, isEdgePress);
    }

    /// <summary>Opens the classic Yes/No confirmation menu before clearing the active Spellmaker draft.</summary>
    public void OpenClearConfirmMenu()
    {
        runtime.Data.Nav.StackedMenuOpenCursor = runtime.Data.Nav.CursorPos;
        runtime.Submodals.SpellmakerEditor.SubOverlay = SpellmakerSubOverlayKind.ClearConfirmMenu;
    }

    /// <summary>Polls the Yes/No Spellmaker draft clear confirmation menu.</summary>
    public void UpdateClearConfirmMenu()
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

    /// <summary>Re-evaluates slot cost and closes the active Spellmaker parameter form back to the canvas.</summary>
    public void CloseEffectForm()
    {
        spellmakerTransitions.HoldSpellmakerPaletteRefresh(
            () =>
            {
                ref var sm = ref runtime.Submodals.SpellmakerEditor;
                sm.ClearConfirmTextColor = 0xA0;
                spellmaker.EvaluateSlotEffectCost(sm.FormSlotIndex);
                spellmaker.UpdateElementRequirement();
                sm.NameDrawnAtEditY = false;
                runtime.Submodals.SpellmakerLists.StatusLine = $"Configured {spellmaker.FormatEffectName(sm.FormSlotIndex)}.";
                sm.SubOverlay = SpellmakerSubOverlayKind.None;
            },
            hideCursor: false);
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

    private void HandleEffectFormKeyboard(SpellmakerFormDescriptor form, ref ShopSpellmakerEditorState sm)
    {
        var ctrlCount = form.Controls.Count;

        if (ctrlCount <= 0)
            return;

        var controls = menuHost.Controls;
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
}
