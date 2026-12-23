namespace ArenaRE;

/// <summary>Drives the Spellmaker Effects action submenu and scrollable effect/kind/slot/target/element pickers.</summary>
[Level]
public class LevelShopSpellmakerPickerController(
    AppMenuHost menuHost,
    WorldSpellmaker spellmaker,
    LevelShopServiceRenderer renderer,
    LevelShopRuntime runtime,
    LevelShopSpellmakerTransitions spellmakerTransitions,
    LevelShopSpellmakerPickerBuilder pickerBuilder)
{
    /// <summary>Opens the add-effect picker directly when empty, or the Effects action menu when slots exist.</summary>
    public void HandleEffectsButton()
    {
        if (spellmaker.Draft.ActiveEffectCount == 0)
        {
            pickerBuilder.OpenAddEffectPicker();
            return;
        }

        runtime.Submodals.SpellmakerEditor.SubOverlay = SpellmakerSubOverlayKind.EffectsActionMenu;
    }

    /// <summary>Opens the Spellmaker target-mode picker list.</summary>
    public void OpenTargetPicker() => pickerBuilder.OpenTargetPicker();

    /// <summary>Opens the Spellmaker elemental school picker list.</summary>
    public void OpenElementPicker() => pickerBuilder.OpenElementPicker();

    /// <summary>Polls the Effects action submenu (Add, Modify, Delete, Cancel).</summary>
    public void UpdateActionMenu()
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
            3);

        if (chosen < 0)
        {
            var kb = menuHost.Keyboard;

            if (kb.IsKeyPressed(Keys.A))
                chosen = 0;
            else if (kb.IsKeyPressed(Keys.M))
                chosen = 1;
            else if (kb.IsKeyPressed(Keys.D))
                chosen = 2;
        }

        if (chosen < 0 || chosen >= 3)
            return;

        var actionIndex = chosen;
        spellmakerTransitions.StartSpellmakerActionMenuDissolveOut(() => DispatchActionIndex(actionIndex));
    }

    /// <summary>Polls the active Spellmaker scrollable picker list and applies the chosen entry.</summary>
    public void UpdatePickerList()
    {
        if (menuHost.Controls.MenuCancel.WasPressed || (menuHost.CanAcceptRawClick && menuHost.Mouse.IsSecondaryPressed()))
        {
            spellmakerTransitions.StartSpellmakerActionMenuDissolveOut(
                () => runtime.Submodals.SpellmakerEditor.SubOverlay = SpellmakerSubOverlayKind.None);
            return;
        }

        var lists = runtime.Submodals.SpellmakerLists;
        var scroll = lists.ListScroll;
        var selected = lists.ListSelected;
        var chosen = ShopInputHelper.PollListWindowSelection(
            menuHost,
            in renderer.Hits.ListLayout,
            runtime.Data.Nav.CursorPos,
            lists.PickerLabels.Count,
            ref scroll,
            ref selected);
        lists.ListScroll = scroll;
        lists.ListSelected = selected;

        if (chosen < 0 || chosen >= lists.PickerValueMap.Count)
            return;

        ApplyPickerSelection(chosen, lists.PickerValueMap[chosen]);
    }

    /// <summary>Opens the parameter form editor for the given effect slot index.</summary>
    public void OpenEffectForm(int slotIdx) =>
        spellmakerTransitions.HoldEffectFormOpen(() => ActivateEffectForm(slotIdx));

    /// <summary>Executes an Effects action menu selection by index for Modern UI.</summary>
    public void ModernSelectAction(int index)
    {
        if ((uint)index < 3u)
            DispatchActionIndex(index);
    }

    /// <summary>Applies a picker list row selection by absolute index for Modern UI.</summary>
    public void ModernSelectPickerRow(int index)
    {
        var lists = runtime.Submodals.SpellmakerLists;

        if ((uint)index < (uint)lists.PickerValueMap.Count)
            ApplyPickerSelection(index, lists.PickerValueMap[index]);
    }

    /// <summary>Cancels the active Spellmaker action menu or picker sub-overlay for Modern UI.</summary>
    public void ModernCancelSubOverlay() =>
        runtime.Submodals.SpellmakerEditor.SubOverlay = SpellmakerSubOverlayKind.None;

    private void DispatchActionIndex(int index)
    {
        switch (index)
        {
            case 0:
                if (spellmaker.Draft.HasFreeSlot)
                    pickerBuilder.OpenAddEffectPicker();

                break;
            case 1:
                OpenSlotPicker(isDelete: false);
                break;
            case 2:
                OpenSlotPicker(isDelete: true);
                break;
            default:
                runtime.Submodals.SpellmakerEditor.SubOverlay = SpellmakerSubOverlayKind.None;
                break;
        }
    }

    private void ActivateEffectForm(int slotIdx)
    {
        ref var sm = ref runtime.Submodals.SpellmakerEditor;
        sm.FormSlotIndex = slotIdx;
        sm.FormSelectedControl = 0;
        spellmaker.Draft.ActiveSlot = slotIdx;
        spellmaker.EvaluateSlotEffectCost(slotIdx);
        sm.SubOverlay = SpellmakerSubOverlayKind.EffectForm;
    }

    private void OpenSlotPicker(bool isDelete)
    {
        var lists = runtime.Submodals.SpellmakerLists;
        var slotCount = pickerBuilder.PopulateActiveSlotPicker();

        if (slotCount == 0)
        {
            runtime.Submodals.SpellmakerEditor.SubOverlay = SpellmakerSubOverlayKind.None;
            return;
        }

        if (slotCount == 1)
        {
            var onlySlot = lists.PickerValueMap[0];

            if (isDelete)
            {
                spellmaker.RemoveEffectSlot(onlySlot);
                lists.StatusLine = "Effect removed.";
                runtime.Submodals.SpellmakerEditor.SubOverlay = SpellmakerSubOverlayKind.None;
            }
            else OpenEffectForm(onlySlot);

            return;
        }

        var purpose = isDelete ? SpellmakerPickerPurpose.DeleteSlot : SpellmakerPickerPurpose.ModifySlot;
        pickerBuilder.OpenPickerOverlay(purpose, applyInitialHeldClick: false);
    }

    private void ApplyPickerSelection(int chosen, int pickedValue)
    {
        ref var sm = ref runtime.Submodals.SpellmakerEditor;
        var lists = runtime.Submodals.SpellmakerLists;

        switch (sm.PickerPurpose)
        {
            case SpellmakerPickerPurpose.Effect:
                SelectEffectFamily(pickedValue);
                break;
            case SpellmakerPickerPurpose.Kind:
                SelectEffectKind((byte)pickedValue);
                break;
            case SpellmakerPickerPurpose.SubKind:
                FinalizeAddEffect(sm.PendingEffectId, sm.PendingKind, (byte)pickedValue);
                break;
            case SpellmakerPickerPurpose.ModifySlot:
                OpenEffectForm(pickedValue);
                break;
            case SpellmakerPickerPurpose.DeleteSlot:
                ApplyDeleteSlotSelection(pickedValue);
                break;
            case SpellmakerPickerPurpose.Target:
                ApplyTargetSelection(lists.PickerLabels[chosen], pickedValue);
                break;
            case SpellmakerPickerPurpose.Element:
                ApplyElementSelection(lists.PickerLabels[chosen], pickedValue);
                break;
        }
    }

    private void ApplyDeleteSlotSelection(int slotIndex) =>
        spellmakerTransitions.HoldSpellmakerPaletteRefresh(
            () =>
            {
                spellmaker.RemoveEffectSlot(slotIndex);
                runtime.Submodals.SpellmakerLists.StatusLine = "Effect removed.";
                runtime.Submodals.SpellmakerEditor.SubOverlay = SpellmakerSubOverlayKind.None;
            },
            hideCursor: false);

    private void ApplyTargetSelection(string targetLabel, int pickedValue) =>
        spellmakerTransitions.HoldSpellmakerPaletteRefresh(
            () =>
            {
                spellmaker.TrySetTargetType((SpellmakerTargetType)pickedValue);
                runtime.Submodals.SpellmakerEditor.NameDrawnAtEditY = false;
                runtime.Submodals.SpellmakerLists.StatusLine = $"Target set to {targetLabel}.";
                runtime.Submodals.SpellmakerEditor.SubOverlay = SpellmakerSubOverlayKind.None;
            },
            hideCursor: false);

    private void ApplyElementSelection(string elemLabel, int pickedValue) =>
        spellmakerTransitions.HoldSpellmakerPaletteRefresh(
            () =>
            {
                spellmaker.TrySetElement((SpellmakerElement)pickedValue);
                runtime.Submodals.SpellmakerEditor.NameDrawnAtEditY = false;
                runtime.Submodals.SpellmakerLists.StatusLine = $"Element set to {elemLabel}.";
                runtime.Submodals.SpellmakerEditor.SubOverlay = SpellmakerSubOverlayKind.None;
            },
            hideCursor: false);

    private void SelectEffectFamily(int effectId)
    {
        runtime.Submodals.SpellmakerEditor.PendingEffectId = effectId;
        var kinds = spellmaker.GetKindOptions(effectId);

        if (kinds.Count > 0)
        {
            pickerBuilder.PopulateIndexedSubPicker(kinds, SpellmakerPickerPurpose.Kind);
            return;
        }

        FinalizeAddEffect(effectId, 0, 0);
    }

    private void SelectEffectKind(byte kind)
    {
        ref var sm = ref runtime.Submodals.SpellmakerEditor;
        sm.PendingKind = kind;
        var subKinds = spellmaker.GetSubKindOptions(sm.PendingEffectId, kind);

        if (subKinds.Count > 0)
        {
            pickerBuilder.PopulateIndexedSubPicker(subKinds, SpellmakerPickerPurpose.SubKind);
            return;
        }

        FinalizeAddEffect(sm.PendingEffectId, kind, 0);
    }

    private void FinalizeAddEffect(int effectId, byte kind, byte subKind)
    {
        if (!spellmaker.Draft.HasFreeSlot)
        {
            runtime.Submodals.SpellmakerLists.StatusLine = "Could not add selected effect to draft.";
            runtime.Submodals.SpellmakerEditor.SubOverlay = SpellmakerSubOverlayKind.None;
            return;
        }

        spellmakerTransitions.HoldEffectFormOpen(() =>
        {
            if (spellmaker.TryAddEffect(effectId, kind, subKind, out var slotIdx))
            {
                ActivateEffectForm(slotIdx);
                return;
            }

            runtime.Submodals.SpellmakerLists.StatusLine = "Could not add selected effect to draft.";
            runtime.Submodals.SpellmakerEditor.SubOverlay = SpellmakerSubOverlayKind.None;
        });
    }
}
