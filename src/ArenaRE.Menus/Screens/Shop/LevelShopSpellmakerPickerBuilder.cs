namespace ArenaRE;

/// <summary>Populates Spellmaker target, element, effect, kind, sub-kind, and slot picker lists.</summary>
[Level]
public class LevelShopSpellmakerPickerBuilder(
    AppMenuHost menuHost,
    WorldSpellmaker spellmaker,
    LevelShopRuntime runtime)
{
    /// <summary>Populates and opens the Spellmaker target-mode picker list.</summary>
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

    /// <summary>Populates and opens the Spellmaker elemental school picker list.</summary>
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

    /// <summary>Populates and opens the craftable compatible effect family picker list.</summary>
    public void OpenAddEffectPicker()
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

    /// <summary>Populates the picker lists with active effect slots and returns the number of populated slots.</summary>
    public int PopulateActiveSlotPicker()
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

        return lists.PickerValueMap.Count;
    }

    /// <summary>Populates a 0-indexed sub-picker list (effect kind or sub-kind) and opens the picker overlay.</summary>
    public void PopulateIndexedSubPicker(IReadOnlyList<string> labels, SpellmakerPickerPurpose purpose)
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

    /// <summary>Activates the picker list sub-overlay for <paramref name="purpose"/> with initial scroll/selection.</summary>
    public void OpenPickerOverlay(SpellmakerPickerPurpose purpose, bool applyInitialHeldClick)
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
}
