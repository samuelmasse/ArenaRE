namespace ArenaRE;

/// <summary>
/// Live data model and KBM/Controller driver for the Illuminated Parchment Modern Spellmaker
/// and its ornate teal-gold filigree sub-modals (picker lists, effect parameter forms, and notices).
/// </summary>
[App]
public class ModernSpellmakerData(
    AppWorldLifecycle lifecycle,
    AppModernControls modernControls,
    ModernMenuFocus menuFocus)
{
    /// <summary>Maximum visible rows in the Spellmaker picker list modal.</summary>
    public const int MaxPickerRows = 9;

    /// <summary>Maximum parameter controls rendered in an Effect Form modal.</summary>
    public const int MaxFormControls = 7;

    private readonly string[] slotTitles = new string[SpellmakerDraft.MaxEffectSlots];
    private readonly string[] slotDescs = new string[SpellmakerDraft.MaxEffectSlots];
    private readonly bool[] slotOccupied = new bool[SpellmakerDraft.MaxEffectSlots];
    private readonly string[] pickerRows = new string[MaxPickerRows];
    private readonly string[] formLabels = new string[MaxFormControls];
    private readonly string[] formValues = new string[MaxFormControls];
    private readonly bool[] formIsCheckbox = new bool[MaxFormControls];
    private ModernSpellmakerSnap snap = ModernSpellmakerSnap.CreateEmpty();

    /// <summary>Gets whether a gamepad is currently active.</summary>
    public bool IsGamepadActive => snap.IsGamepadActive;
    /// <summary>Gets the active Spellmaker sub-overlay kind.</summary>
    public SpellmakerSubOverlayKind SubOverlay => snap.SubOverlay;
    /// <summary>Gets the player's current gold purse readout.</summary>
    public string GoldText => snap.GoldText;
    /// <summary>Gets the formatted spell SP and gold inscription cost summary.</summary>
    public string CostSummaryText => snap.CostSummaryText;
    /// <summary>Gets the spell name display string (including caret when editing).</summary>
    public string SpellNameDisplay => snap.SpellNameDisplay;
    /// <summary>Gets whether custom spell name typing is currently active.</summary>
    public bool IsEditingName => snap.IsEditingName;
    /// <summary>Gets the current Target delivery mode button label.</summary>
    public string TargetLabel => snap.TargetLabel;
    /// <summary>Gets the current Elemental school button label.</summary>
    public string ElementLabel => snap.ElementLabel;
    /// <summary>Gets the Spellmaker feedback status line.</summary>
    public string StatusLine => snap.StatusLine;
    /// <summary>Gets the active picker or action-menu heading.</summary>
    public string PickerTitle => snap.PickerTitle;
    /// <summary>Gets the count of visible picker rows.</summary>
    public int PickerRowCount => snap.PickerScroll.VisibleCount;
    /// <summary>Gets the highlighted picker slot index.</summary>
    public int SelectedPickerSlot => snap.PickerScroll.SelectedSlot;
    /// <summary>Gets the live scroll state for the active picker list.</summary>
    public ModernListScroll PickerListScroll => snap.PickerScroll;
    /// <summary>Gets whether the active picker list spans more than one page.</summary>
    public bool CanScrollPicker => snap.PickerScroll.CanScroll;
    /// <summary>Gets the visible range badge (e.g. <c>1-9 / 28</c>) for the active picker list.</summary>
    public string PickerRangeLabel => snap.PickerScroll.FormatRange();
    /// <summary>Gets the focused Spellmaker workbench column (0=Controls, 1=Effect Slots).</summary>
    public int WorkbenchCol => snap.WorkbenchCol;
    /// <summary>Gets the focused Spellmaker workbench row within <see cref="WorkbenchCol"/>.</summary>
    public int WorkbenchRow => snap.WorkbenchRow;
    /// <summary>Gets the active Effect Form title.</summary>
    public string FormTitle => snap.FormTitle;
    /// <summary>Gets the active Effect Form SP cost badge.</summary>
    public string FormCostText => snap.FormCostText;
    /// <summary>Gets the count of visible Effect Form parameter controls.</summary>
    public int FormControlCount => snap.FormControlCount;
    /// <summary>Gets the focused Effect Form control index.</summary>
    public int SelectedFormControl => snap.SelectedFormControl;
    /// <summary>Gets the active Spellmaker notice message text.</summary>
    public string MessageBoxText => snap.MessageBoxText;

    /// <summary>Gets the heading for effect slot <paramref name="slot"/> (0..2).</summary>
    public string GetSlotTitle(int slot) => slotTitles[slot] ?? string.Empty;
    /// <summary>Gets the expanded description lines for effect slot <paramref name="slot"/> (0..2).</summary>
    public string GetSlotDesc(int slot) => slotDescs[slot] ?? string.Empty;
    /// <summary>Gets whether effect slot <paramref name="slot"/> (0..2) currently holds an effect.</summary>
    public bool IsSlotOccupied(int slot) => slotOccupied[slot];
    /// <summary>Gets the display label for visible picker row <paramref name="slot"/>.</summary>
    public string GetPickerLabel(int slot) => pickerRows[slot] ?? string.Empty;
    /// <summary>Gets the human-readable parameter name for form control <paramref name="index"/>.</summary>
    public string GetFormLabel(int index) => formLabels[index] ?? string.Empty;
    /// <summary>Gets the formatted value text for form control <paramref name="index"/>.</summary>
    public string GetFormValue(int index) => formValues[index] ?? string.Empty;
    /// <summary>Gets whether form control <paramref name="index"/> is a boolean checkbox.</summary>
    public bool IsFormCheckbox(int index) => formIsCheckbox[index];

    /// <summary>Refreshes all Spellmaker draft and sub-overlay values and optionally polls Modern controls.</summary>
    public void Update(ShopServiceState shop, bool pollInput = true)
    {
        snap.Shop = shop;
        snap.IsGamepadActive = menuFocus.IsGamepadActive;
        var session = lifecycle.ActiveWorld?.Get<WorldSession>();
        snap.GoldText = session != null ? $"Gold: {session.Player.Status.Gold:N0} GP" : "Gold: 0 GP";

        var model = shop.BuildModernRenderModel();

        if (model.Payloads.Spellmaker is not { } sm)
            return;

        snap.SubOverlay = sm.SubOverlay;
        snap.IsEditingName = shop.Runtime.Submodals.SpellmakerEditor.EditingName;
        snap.StatusLine = sm.StatusLine ?? string.Empty;

        if (sm.SubOverlay != snap.LastSubOverlay || sm.Picker.SubListTitle != snap.LastPickerTitle)
        {
            snap.LastSubOverlay = sm.SubOverlay;
            snap.LastPickerTitle = sm.Picker.SubListTitle ?? string.Empty;
            snap.PickerScroll.Reset(MaxPickerRows);
        }

        PopulateDraftSummary(in sm);
        PopulatePicker(in sm);
        PopulateForm(in sm);
        snap.MessageBoxText = ModernShopRowParser.CleanText(sm.MessageBoxText);

        if (pollInput && !shop.IsTransitioning && !snap.IsEditingName)
            PollControls(in sm);
    }

    /// <summary>Invokes a primary Spellmaker workbench action (0=Effects..8=DismissMsg).</summary>
    public void InvokeAction(int action) => snap.Shop?.ModernSpellmakerAction(action);

    /// <summary>Opens the form for an occupied slot or the effect picker for an empty slot.</summary>
    public void ClickSlot(int slot) => snap.Shop?.ModernSpellmakerClickSlot(slot);

    /// <summary>Activates visible picker or action-menu slot <paramref name="slot"/>.</summary>
    public void ActivatePickerSlot(int slot)
    {
        if (snap.Shop == null || (uint)slot >= (uint)snap.PickerScroll.VisibleCount)
            return;

        snap.PickerScroll.SelectedSlot = slot;
        var abs = snap.PickerScroll.ScrollOffset + slot;

        if (snap.SubOverlay == SpellmakerSubOverlayKind.EffectsActionMenu)
            snap.Shop.ModernSpellmakerSelectActionMenu(abs);
        else if (snap.SubOverlay == SpellmakerSubOverlayKind.PickerList)
            snap.Shop.ModernSpellmakerSelectPickerRow(abs);
    }

    /// <summary>Scrolls the active picker list by <paramref name="delta"/> rows.</summary>
    public void ScrollPicker(int delta)
    {
        if (snap.PickerScroll.ScrollBy(delta) && snap.Shop?.BuildModernRenderModel().Payloads.Spellmaker is { } sm)
            PopulatePicker(in sm);
    }

    /// <summary>Applies mouse wheel scrolling to the active picker list.</summary>
    public void ScrollPickerWheel(float wheelY)
    {
        if (snap.PickerScroll.ScrollByWheel(wheelY) && snap.Shop?.BuildModernRenderModel().Payloads.Spellmaker is { } sm)
            PopulatePicker(in sm);
    }

    /// <summary>Sets picker scroll offset from a normalized scrollbar track fraction.</summary>
    public void SetPickerScrollFraction(float fraction)
    {
        if (snap.PickerScroll.SetFraction(fraction) && snap.Shop?.BuildModernRenderModel().Payloads.Spellmaker is { } sm)
            PopulatePicker(in sm);
    }

    /// <summary>Steps an active Effect Form parameter control up or down.</summary>
    public void StepFormControl(int index, int direction) => snap.Shop?.ModernSpellmakerStepForm(index, direction);

    /// <summary>Cancels the active Spellmaker action menu or picker overlay.</summary>
    public void CancelSubOverlay() => snap.Shop?.ModernSpellmakerCancelSubOverlay();

    /// <summary>Clears cached Spellmaker references on unmount.</summary>
    public void Reset()
    {
        snap.Shop = null;
        snap.PickerScroll.Reset(MaxPickerRows);
        snap.WorkbenchCol = 0;
        snap.WorkbenchRow = 3;
    }

    private void PopulateDraftSummary(in ShopSpellmakerView sm)
    {
        var engine = sm.Engine;
        var draft = engine.Draft;
        var rawName = sm.SpellNameInput.Length > 0 ? sm.SpellNameInput : draft.Name;
        snap.SpellNameDisplay = snap.IsEditingName
            ? $"{rawName}_"
            : (rawName.Length > 0 ? rawName : "<Click to Name Spell>");

        var cost = engine.ComputeCostSummary();
        snap.CostSummaryText = cost.HasValue
            ? $"Cast Cost: {cost.Value.CastingSpCost} SP   |   Inscribe: {cost.Value.GoldCreationPrice:N0} GP"
            : "Cast Cost: 0 SP   |   Inscribe: 0 GP";

        snap.TargetLabel = $"TARGET:  {ModernSpellmakerSnap.FormatTarget(draft.TargetType)}";
        var needsElem = engine.IsElementRequired();
        snap.ElementLabel = needsElem ? $"ELEMENT:  {ModernSpellmakerSnap.FormatElement(draft.Element)}" : "ELEMENT:  Not Required";

        for (var s = 0; s < SpellmakerDraft.MaxEffectSlots; s++)
        {
            var occupied = draft.GetEffectId(s) != SpellmakerDraft.EmptySlot;
            slotOccupied[s] = occupied;

            if (!occupied)
            {
                slotTitles[s] = $"EFFECT {s + 1}  —  Empty Slot";
                slotDescs[s] = "Click to add a magical effect to this spell.";
                continue;
            }

            slotTitles[s] = $"EFFECT {s + 1}  —  {engine.FormatEffectName(s)}";
            var lines = engine.FormatEffectDescription(s);
            slotDescs[s] = lines.Count > 0 ? string.Join('\n', lines) : "Click to adjust magnitude, duration, or chance.";
        }
    }

    private void PopulatePicker(in ShopSpellmakerView sm)
    {
        var isAction = sm.SubOverlay == SpellmakerSubOverlayKind.EffectsActionMenu;
        var source = isAction ? sm.Picker.SubMenuOptions : sm.Picker.SubListItems;
        var rawTitle = isAction ? (sm.Picker.SubMenuTitle ?? "EFFECTS") : (sm.Picker.SubListTitle ?? "SELECT OPTION");
        snap.PickerTitle = ModernShopRowParser.CleanText(rawTitle).ToUpperInvariant();

        if (source == null || source.Count == 0)
        {
            snap.PickerScroll.SyncTotal(0, MaxPickerRows);
            return;
        }

        snap.PickerScroll.SyncTotal(source.Count, MaxPickerRows);

        for (var i = 0; i < snap.PickerScroll.VisibleCount; i++)
            pickerRows[i] = ModernShopRowParser.CleanText(source[snap.PickerScroll.ScrollOffset + i]);
    }

    private void PopulateForm(in ShopSpellmakerView sm)
    {
        if (sm.SubOverlay != SpellmakerSubOverlayKind.EffectForm || sm.ActiveForm is not { } formView)
        {
            snap.FormControlCount = 0;
            return;
        }

        snap.FormTitle = ModernShopRowParser.CleanText(formView.EffectTitle).ToUpperInvariant();
        snap.FormCostText = $"Effect Cost: {formView.DisplayedSlotCost} SP";
        snap.SelectedFormControl = formView.SelectedControlIndex;
        var controls = formView.Form.Controls;
        var count = Math.Min(MaxFormControls, controls.Count);
        snap.FormControlCount = count;

        for (var i = 0; i < count; i++)
        {
            var ctrl = controls[i];
            var val = sm.Engine.Draft.ReadSlotWord(formView.SlotIndex, ctrl.FieldOffset);
            formIsCheckbox[i] = ctrl.IsCheckbox;
            formLabels[i] = ModernSpellmakerSnap.DescribeControl(in ctrl, i);

            if (ctrl.IsCheckbox)
            {
                var bitSet = (val & ctrl.MaxOrMask) != 0;
                var active = bitSet == (ctrl.LinkWord < 0);
                formValues[i] = active ? "ENABLED" : "OFF";
            }
            else formValues[i] = val.ToString(CultureInfo.InvariantCulture);
        }
    }

    private void PollControls(in ShopSpellmakerView sm)
    {
        if (sm.SubOverlay == SpellmakerSubOverlayKind.MessageBox)
        {
            if (modernControls.MenuConfirm.WasPressed || modernControls.MenuCancel.WasPressed)
                InvokeAction(8);

            return;
        }

        if (sm.SubOverlay is SpellmakerSubOverlayKind.EffectsActionMenu or SpellmakerSubOverlayKind.PickerList)
        {
            if (modernControls.MenuCancel.WasPressed) { CancelSubOverlay(); return; }

            var navY = modernControls.MenuNavigate.DigitalStep.Y;
            var moved = (navY != 0 && menuFocus.StepList(ref snap.PickerScroll, navY))
                | snap.PickerScroll.ScrollByStick(modernControls.MenuScroll.Value.Y, 1f / 60f);

            if (moved) PopulatePicker(in sm);
            if (modernControls.MenuConfirm.WasPressed && menuFocus.ShowFocusHighlight && snap.PickerScroll.VisibleCount > 0)
                ActivatePickerSlot(snap.PickerScroll.SelectedSlot);

            return;
        }

        if (sm.SubOverlay == SpellmakerSubOverlayKind.EffectForm)
        {
            if (modernControls.MenuConfirm.WasPressed || modernControls.MenuCancel.WasPressed) { InvokeAction(7); return; }

            var nav = modernControls.MenuNavigate.DigitalStep;
            var adj = modernControls.MenuAdjust.DigitalStep;

            if (nav.Y != 0 && snap.FormControlCount > 0)
            {
                var next = (snap.SelectedFormControl + nav.Y + snap.FormControlCount) % snap.FormControlCount;
                snap.Shop!.Runtime.Submodals.SpellmakerEditor.FormSelectedControl = next;
            }
            else if ((nav.X != 0 || adj != 0) && snap.FormControlCount > 0)
                StepFormControl(snap.SelectedFormControl, nav.X != 0 ? nav.X : adj);

            return;
        }

        PollWorkbenchControls();
    }

    private void PollWorkbenchControls()
    {
        if (modernControls.MenuCancel.WasPressed) { InvokeAction(6); return; }

        var nav = modernControls.MenuNavigate.DigitalStep;

        if (nav.X != 0)
        {
            snap.WorkbenchCol = snap.WorkbenchCol == 0 ? 1 : 0;
            snap.WorkbenchRow = snap.WorkbenchCol == 0
                ? Math.Clamp(snap.WorkbenchRow, 0, 6)
                : Math.Clamp(snap.WorkbenchRow, 0, SpellmakerDraft.MaxEffectSlots - 1);
        }

        if (nav.Y != 0)
        {
            var maxRows = snap.WorkbenchCol == 0 ? 7 : SpellmakerDraft.MaxEffectSlots;
            snap.WorkbenchRow = menuFocus.StepWrapping(snap.WorkbenchRow, nav.Y, maxRows);
        }

        if (!modernControls.MenuConfirm.WasPressed || !menuFocus.ShowFocusHighlight)
            return;

        if (snap.WorkbenchCol == 1)
        {
            ClickSlot(Math.Clamp(snap.WorkbenchRow, 0, SpellmakerDraft.MaxEffectSlots - 1));
            return;
        }

        var action = snap.WorkbenchRow switch
        {
            0 => 3, 1 => 1, 2 => 2, 3 => 0, 4 => 4, 5 => 5, _ => 6,
        };
        InvokeAction(action);
    }
}
