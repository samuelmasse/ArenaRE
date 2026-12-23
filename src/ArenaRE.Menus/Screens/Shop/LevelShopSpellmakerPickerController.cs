namespace ArenaRE;

/// <summary>Drives the Spellmaker Effects action submenu and scrollable effect/kind/slot/target/element pickers.</summary>
[Level]
public class LevelShopSpellmakerPickerController(
    AppMenuHost menuHost,
    WorldSpellmaker spellmaker,
    LevelShopServiceRenderer renderer,
    LevelShopRuntime runtime,
    LevelShopSpellmakerTransitions spellmakerTransitions)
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

        OpenPickerOverlay(SpellmakerPickerPurpose.Target, applyInitialHeldClick: true);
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

        OpenPickerOverlay(SpellmakerPickerPurpose.Element, applyInitialHeldClick: true);
    }

    /// <summary>Polls the Effects action submenu (Add, Modify, Delete, Cancel).</summary>
    public void UpdateActionMenu()
    {
        ref var sm = ref runtime.Submodals.SpellmakerEditor;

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

    private void DispatchActionIndex(int index)
    {
        switch (index)
        {
            case 0:
                if (spellmaker.Draft.HasFreeSlot)
                    OpenAddEffectPicker();

                break;
            case 1: OpenSlotPicker(isDelete: false); break;
            case 2: OpenSlotPicker(isDelete: true); break;
            default: runtime.Submodals.SpellmakerEditor.SubOverlay = SpellmakerSubOverlayKind.None; break;
        }
    }

    /// <summary>Polls the active Spellmaker scrollable picker list and applies the chosen entry.</summary>
    public void UpdatePickerList()
    {
        ref var sm = ref runtime.Submodals.SpellmakerEditor;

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

    private void ActivateEffectForm(int slotIdx)
    {
        ref var sm = ref runtime.Submodals.SpellmakerEditor;
        sm.FormSlotIndex = slotIdx;
        sm.FormSelectedControl = 0;
        spellmaker.Draft.ActiveSlot = slotIdx;
        spellmaker.EvaluateSlotEffectCost(slotIdx);
        sm.SubOverlay = SpellmakerSubOverlayKind.EffectForm;
    }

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

        OpenPickerOverlay(SpellmakerPickerPurpose.Effect, applyInitialHeldClick: false);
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

        OpenPickerOverlay(isDelete ? SpellmakerPickerPurpose.DeleteSlot : SpellmakerPickerPurpose.ModifySlot, applyInitialHeldClick: false);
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
                spellmakerTransitions.HoldSpellmakerPaletteRefresh(
                    () =>
                    {
                        spellmaker.RemoveEffectSlot(pickedValue);
                        runtime.Submodals.SpellmakerLists.StatusLine = "Effect removed.";
                        runtime.Submodals.SpellmakerEditor.SubOverlay = SpellmakerSubOverlayKind.None;
                    },
                    hideCursor: false);
                break;

            case SpellmakerPickerPurpose.Target:
            {
                var targetLabel = lists.PickerLabels[chosen];
                spellmakerTransitions.HoldSpellmakerPaletteRefresh(
                    () =>
                    {
                        spellmaker.TrySetTargetType((SpellmakerTargetType)pickedValue);
                        runtime.Submodals.SpellmakerEditor.NameDrawnAtEditY = false;
                        runtime.Submodals.SpellmakerLists.StatusLine = $"Target set to {targetLabel}.";
                        runtime.Submodals.SpellmakerEditor.SubOverlay = SpellmakerSubOverlayKind.None;
                    },
                    hideCursor: false);
                break;
            }

            case SpellmakerPickerPurpose.Element:
            {
                var elemLabel = lists.PickerLabels[chosen];
                spellmakerTransitions.HoldSpellmakerPaletteRefresh(
                    () =>
                    {
                        spellmaker.TrySetElement((SpellmakerElement)pickedValue);
                        runtime.Submodals.SpellmakerEditor.NameDrawnAtEditY = false;
                        runtime.Submodals.SpellmakerLists.StatusLine = $"Element set to {elemLabel}.";
                        runtime.Submodals.SpellmakerEditor.SubOverlay = SpellmakerSubOverlayKind.None;
                    },
                    hideCursor: false);
                break;
            }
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

        OpenPickerOverlay(purpose, applyInitialHeldClick: false);
    }

    private void OpenPickerOverlay(SpellmakerPickerPurpose purpose, bool applyInitialHeldClick)
    {
        ref var sm = ref runtime.Submodals.SpellmakerEditor;
        var lists = runtime.Submodals.SpellmakerLists;
        sm.PickerPurpose = purpose;
        lists.ListScroll = 0;
        lists.ListSelected = ResolveInitialPickerSelection(lists.PickerLabels.Count, applyInitialHeldClick);
        sm.SubOverlay = SpellmakerSubOverlayKind.PickerList;
    }

    private int ResolveInitialPickerSelection(int itemCount, bool applyInitialHeldClick)
    {
        if (!applyInitialHeldClick || itemCount <= 1 || menuHost.IsModernUiActive || !menuHost.Mouse.IsMainDown())
            return 0;

        var linesRect = ClassicUiListRenderer.PanelSpecs[(int)ArenaListKind.Spellmaker].Rects.LinesRect;
        var cursor = runtime.Data.Nav.CursorPos;

        if (!AppMenuHost.ContainsInclusive(linesRect, cursor))
            return 0;

        var rowHeight = menuHost.Ui.ArenaFont?.Height ?? 9;
        var rowY = linesRect.Min.Y;
        var clickedIdx = 0;

        for (var step = 0; step < itemCount - 1; step++)
        {
            rowY += rowHeight;

            if (cursor.Y > rowY)
                clickedIdx++;
        }

        return Math.Clamp(clickedIdx, 0, itemCount - 1);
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
