namespace ArenaRE;

/// <summary>
/// Live data model and KBM/Controller driver for the Illuminated Parchment Modern Spellmaker
/// and its ornate teal-gold filigree sub-modals (picker lists, effect parameter forms, and notices).
/// </summary>
[App]
public class ModernSpellmakerData(
    AppWorldLifecycle lifecycle,
    AppModernControls modernControls,
    RootUiCursor uiCursor)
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
    public int PickerRowCount => snap.PickerRowCount;
    /// <summary>Gets the highlighted picker slot index.</summary>
    public int SelectedPickerSlot => snap.SelectedPickerSlot;
    /// <summary>Gets whether the active picker list spans more than one page.</summary>
    public bool CanScrollPicker => snap.TotalPickerCount > MaxPickerRows;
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
        snap.IsGamepadActive = modernControls.Actions.Devices.ActiveDevice == InputDeviceKind.Gamepad || uiCursor.IsHiddenByGamepad;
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
            snap.PickerScroll = 0;
            snap.SelectedPickerSlot = 0;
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
        if (snap.Shop == null || (uint)slot >= (uint)snap.PickerRowCount)
            return;

        snap.SelectedPickerSlot = slot;
        var abs = snap.PickerScroll + slot;

        if (snap.SubOverlay == SpellmakerSubOverlayKind.EffectsActionMenu)
            snap.Shop.ModernSpellmakerSelectActionMenu(abs);
        else if (snap.SubOverlay == SpellmakerSubOverlayKind.PickerList)
            snap.Shop.ModernSpellmakerSelectPickerRow(abs);
    }

    /// <summary>Scrolls the active picker list by <paramref name="delta"/> rows.</summary>
    public void ScrollPicker(int delta)
    {
        var maxScroll = Math.Max(0, snap.TotalPickerCount - MaxPickerRows);
        snap.PickerScroll = Math.Clamp(snap.PickerScroll + delta, 0, maxScroll);
    }

    /// <summary>Steps an active Effect Form parameter control up or down.</summary>
    public void StepFormControl(int index, int direction) => snap.Shop?.ModernSpellmakerStepForm(index, direction);

    /// <summary>Cancels the active Spellmaker action menu or picker overlay.</summary>
    public void CancelSubOverlay() => snap.Shop?.ModernSpellmakerCancelSubOverlay();

    /// <summary>Clears cached Spellmaker references on unmount.</summary>
    public void Reset()
    {
        snap.Shop = null;
        snap.PickerScroll = 0;
        snap.SelectedPickerSlot = 0;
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

        snap.TargetLabel = $"TARGET:  {FormatTarget(draft.TargetType)}";
        var needsElem = engine.IsElementRequired();
        snap.ElementLabel = needsElem ? $"ELEMENT:  {FormatElement(draft.Element)}" : "ELEMENT:  Not Required";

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
            snap.TotalPickerCount = 0;
            snap.PickerRowCount = 0;
            snap.SelectedPickerSlot = 0;
            return;
        }

        snap.TotalPickerCount = source.Count;
        snap.PickerScroll = Math.Clamp(snap.PickerScroll, 0, Math.Max(0, source.Count - MaxPickerRows));
        var count = Math.Min(MaxPickerRows, Math.Max(0, source.Count - snap.PickerScroll));

        for (var i = 0; i < count; i++)
            pickerRows[i] = ModernShopRowParser.CleanText(source[snap.PickerScroll + i]);

        snap.PickerRowCount = count;
        snap.SelectedPickerSlot = Math.Clamp(snap.SelectedPickerSlot, 0, Math.Max(0, count - 1));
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
            formLabels[i] = DescribeControl(in ctrl, i);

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

            if (navY != 0 && snap.PickerRowCount > 0) StepPicker(navY);
            if (modernControls.MenuConfirm.WasPressed && snap.PickerRowCount > 0) ActivatePickerSlot(snap.SelectedPickerSlot);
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

        if (modernControls.MenuCancel.WasPressed)
            InvokeAction(6);
    }

    private void StepPicker(int deltaY)
    {
        var next = snap.SelectedPickerSlot + deltaY;

        if (next < 0) { snap.PickerScroll = Math.Max(0, snap.PickerScroll - 1); snap.SelectedPickerSlot = 0; }
        else if (next >= snap.PickerRowCount)
        {
            snap.PickerScroll = Math.Min(Math.Max(0, snap.TotalPickerCount - MaxPickerRows), snap.PickerScroll + 1);
            snap.SelectedPickerSlot = Math.Max(0, snap.PickerRowCount - 1);
        }
        else snap.SelectedPickerSlot = next;
    }

    private static string DescribeControl(in SpellmakerControlDescriptor ctrl, int index) => ctrl.FieldOffset switch
    {
        0x00 => "Base Minimum",
        0x06 => "Base Maximum",
        0x0C => "Per-Level Minimum",
        0x12 => "Per-Level Maximum",
        0x18 => "Level Interval / Chance",
        0x1E => "Duration",
        _ => ctrl.IsCheckbox ? $"Option {index + 1}" : $"Parameter {index + 1}",
    };

    private static string FormatTarget(SpellmakerTargetType target) => target switch
    {
        SpellmakerTargetType.Self => "Caster Only",
        SpellmakerTargetType.Touch => "On Touch",
        SpellmakerTargetType.RangedSingle => "Target at Range",
        SpellmakerTargetType.AreaAroundCaster => "Area Around Caster",
        SpellmakerTargetType.RangedArea => "Area at Range",
        _ => target.ToString(),
    };

    private static string FormatElement(SpellmakerElement elem) => elem switch
    {
        SpellmakerElement.Fire => "Fire",
        SpellmakerElement.Cold => "Cold",
        SpellmakerElement.Poison => "Poison",
        SpellmakerElement.Shock => "Shock",
        SpellmakerElement.Magic => "Magic",
        _ => "None",
    };
}
