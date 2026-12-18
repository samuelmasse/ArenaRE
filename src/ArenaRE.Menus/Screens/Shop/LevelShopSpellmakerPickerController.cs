namespace ArenaRE;

/// <summary>Drives the Spellmaker Effects action submenu and scrollable effect/kind/slot/target/element pickers.</summary>
[Level]
public class LevelShopSpellmakerPickerController(
    AppMenuHost menuHost,
    WorldSpellmaker spellmaker,
    LevelShopServiceRenderer renderer,
    LevelShopRuntime runtime)
{
    /// <summary>Opens the add-effect picker directly when empty, or the Effects action menu when slots exist.</summary>
    public void HandleEffectsButton()
    {
        if (spellmaker.Draft.ActiveEffectCount == 0)
        {
            OpenAddEffectPicker();
            return;
        }

        runtime.Submodals.SpellmakerEditor.SubOverlay = SpellmakerSubOverlayKind.EffectsActionMenu;
    }

    /// <summary>Opens the Spellmaker target-mode picker list.</summary>
    public void OpenTargetPicker()
    {
        var lists = runtime.Submodals.SpellmakerLists;
        lists.PickerLabels.Clear();
        lists.PickerValueMap.Clear();

        var targets = spellmaker.GetTargetOptions();

        for (var i = 0; i < targets.Count; i++)
        {
            lists.PickerLabels.Add(targets[i].Name);
            lists.PickerValueMap.Add((int)targets[i].TargetType);
        }

        if (lists.PickerLabels.Count == 0)
        {
            lists.StatusLine = "Target type is fixed by your selected effects.";
            return;
        }

        OpenPickerOverlay(SpellmakerPickerPurpose.Target);
    }

    /// <summary>Opens the Spellmaker elemental school picker list.</summary>
    public void OpenElementPicker()
    {
        var lists = runtime.Submodals.SpellmakerLists;
        lists.PickerLabels.Clear();
        lists.PickerValueMap.Clear();

        var elems = spellmaker.GetElementOptions();

        for (var i = 0; i < elems.Count; i++)
        {
            lists.PickerLabels.Add(elems[i].Name);
            lists.PickerValueMap.Add((int)elems[i].Element);
        }

        OpenPickerOverlay(SpellmakerPickerPurpose.Element);
    }

    /// <summary>Polls the Effects action submenu (Add, Modify, Delete, Cancel).</summary>
    public void UpdateActionMenu()
    {
        var keyboard = menuHost.Keyboard;
        var mouse = menuHost.Mouse;
        ref var sm = ref runtime.Submodals.SpellmakerEditor;

        if (keyboard.IsKeyPressed(Keys.Escape) || mouse.IsSecondaryPressed())
        {
            sm.SubOverlay = SpellmakerSubOverlayKind.None;
            return;
        }

        var options = LevelShopMenuListBuilder.BuildSpellmakerEffectsMenuOptions(spellmaker);
        var chosen = ShopInputHelper.PollStackedMenuSelection(
            keyboard,
            mouse,
            renderer.Hits.MenuRects,
            runtime.Data.Nav.CursorPos,
            options.Count);

        if (chosen < 0 || chosen >= options.Count)
            return;

        switch (options[chosen])
        {
            case "Add Effect":
                OpenAddEffectPicker();
                break;

            case "Modify Effect":
                OpenSlotPicker(isDelete: false);
                break;

            case "Delete Effect":
                OpenSlotPicker(isDelete: true);
                break;

            default:
                sm.SubOverlay = SpellmakerSubOverlayKind.None;
                break;
        }
    }

    /// <summary>Polls the active Spellmaker scrollable picker list and applies the chosen entry.</summary>
    public void UpdatePickerList()
    {
        var keyboard = menuHost.Keyboard;
        var mouse = menuHost.Mouse;
        ref var sm = ref runtime.Submodals.SpellmakerEditor;

        if (keyboard.IsKeyPressed(Keys.Escape) || mouse.IsSecondaryPressed())
        {
            sm.SubOverlay = SpellmakerSubOverlayKind.None;
            return;
        }

        var lists = runtime.Submodals.SpellmakerLists;
        var scroll = lists.ListScroll;
        var selected = lists.ListSelected;
        var chosen = ShopInputHelper.PollListWindowSelection(
            keyboard,
            mouse,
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
    public void OpenEffectForm(int slotIdx)
    {
        ref var sm = ref runtime.Submodals.SpellmakerEditor;
        sm.FormSlotIndex = slotIdx;
        sm.FormSelectedControl = 0;
        spellmaker.Draft.ActiveSlot = slotIdx;
        spellmaker.EvaluateSlotEffectCost(slotIdx);
        sm.SubOverlay = SpellmakerSubOverlayKind.EffectForm;
    }

    private void OpenAddEffectPicker()
    {
        var lists = runtime.Submodals.SpellmakerLists;
        lists.PickerLabels.Clear();
        lists.PickerValueMap.Clear();

        var options = spellmaker.GetEffectOptions();

        for (var i = 0; i < options.Count; i++)
        {
            if (options[i].IsCraftable && options[i].IsCompatibleWithDraft)
            {
                lists.PickerLabels.Add(options[i].Name);
                lists.PickerValueMap.Add(options[i].EffectId);
            }
        }

        if (lists.PickerLabels.Count == 0)
        {
            lists.StatusLine = "No compatible effects remain for this spell.";
            runtime.Submodals.SpellmakerEditor.SubOverlay = SpellmakerSubOverlayKind.None;
            return;
        }

        OpenPickerOverlay(SpellmakerPickerPurpose.Effect);
    }

    private void OpenSlotPicker(bool isDelete)
    {
        var lists = runtime.Submodals.SpellmakerLists;
        lists.PickerLabels.Clear();
        lists.PickerValueMap.Clear();

        for (var slot = 0; slot < SpellmakerDraft.MaxEffectSlots; slot++)
        {
            if (spellmaker.Draft.GetEffectId(slot) == SpellmakerDraft.EmptySlot)
                continue;

            lists.PickerLabels.Add(spellmaker.FormatEffectName(slot));
            lists.PickerValueMap.Add(slot);
        }

        if (lists.PickerValueMap.Count == 0)
        {
            runtime.Submodals.SpellmakerEditor.SubOverlay = SpellmakerSubOverlayKind.None;
            return;
        }

        if (lists.PickerValueMap.Count == 1)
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

        OpenPickerOverlay(isDelete ? SpellmakerPickerPurpose.DeleteSlot : SpellmakerPickerPurpose.ModifySlot);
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
                spellmaker.RemoveEffectSlot(pickedValue);
                lists.StatusLine = "Effect removed.";
                sm.SubOverlay = SpellmakerSubOverlayKind.None;
                break;

            case SpellmakerPickerPurpose.Target:
                spellmaker.TrySetTargetType((SpellmakerTargetType)pickedValue);
                sm.NameDrawnAtEditY = false;
                lists.StatusLine = $"Target set to {lists.PickerLabels[chosen]}.";
                sm.SubOverlay = SpellmakerSubOverlayKind.None;
                break;

            case SpellmakerPickerPurpose.Element:
                spellmaker.TrySetElement((SpellmakerElement)pickedValue);
                sm.NameDrawnAtEditY = false;
                lists.StatusLine = $"Element set to {lists.PickerLabels[chosen]}.";
                sm.SubOverlay = SpellmakerSubOverlayKind.None;
                break;
        }
    }

    private void SelectEffectFamily(int effectId)
    {
        runtime.Submodals.SpellmakerEditor.PendingEffectId = effectId;
        var kinds = spellmaker.GetKindOptions(effectId);

        if (kinds.Count > 0)
        {
            PopulateIndexedSubPicker(kinds, SpellmakerPickerPurpose.Kind);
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
            PopulateIndexedSubPicker(subKinds, SpellmakerPickerPurpose.SubKind);
            return;
        }

        FinalizeAddEffect(sm.PendingEffectId, kind, 0);
    }

    private void PopulateIndexedSubPicker(IReadOnlyList<string> labels, SpellmakerPickerPurpose purpose)
    {
        var lists = runtime.Submodals.SpellmakerLists;
        lists.PickerLabels.Clear();
        lists.PickerValueMap.Clear();

        for (var i = 0; i < labels.Count; i++)
        {
            lists.PickerLabels.Add(labels[i]);
            lists.PickerValueMap.Add(i);
        }

        OpenPickerOverlay(purpose);
    }

    private void OpenPickerOverlay(SpellmakerPickerPurpose purpose)
    {
        ref var sm = ref runtime.Submodals.SpellmakerEditor;
        var lists = runtime.Submodals.SpellmakerLists;
        sm.PickerPurpose = purpose;
        lists.ListScroll = 0;
        lists.ListSelected = 0;
        sm.SubOverlay = SpellmakerSubOverlayKind.PickerList;
    }

    private void FinalizeAddEffect(int effectId, byte kind, byte subKind)
    {
        if (spellmaker.TryAddEffect(effectId, kind, subKind, out var slotIdx))
        {
            OpenEffectForm(slotIdx);
            return;
        }

        runtime.Submodals.SpellmakerLists.StatusLine = "Could not add selected effect to draft.";
        runtime.Submodals.SpellmakerEditor.SubOverlay = SpellmakerSubOverlayKind.None;
    }
}
