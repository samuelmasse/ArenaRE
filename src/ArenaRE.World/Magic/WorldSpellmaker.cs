namespace ArenaRE;

/// <summary>Playthrough-scoped classic Arena Spellmaker editor coordinating draft state, forms, pricing, and text.</summary>
[World]
public class WorldSpellmaker(
    WorldSpellmakerForms forms,
    WorldSpellmakerFormatter formatter,
    WorldSpellmakerPricing pricing)
{
    private readonly SpellmakerDraft draft = new();

    /// <summary>Gets the active mutable spell draft.</summary>
    public SpellmakerDraft Draft => draft;

    /// <summary>Gets the Spellmaker form and catalog resolver.</summary>
    public WorldSpellmakerForms Forms => forms;

    /// <summary>Gets the Spellmaker name and description formatter.</summary>
    public WorldSpellmakerFormatter Formatter => formatter;

    /// <summary>Resets the active spell draft.</summary>
    public void ResetDraft() => draft.Clear();

    /// <summary>Loads an existing <see cref="SpellDefinition"/> into the draft and resolves slot metadata.</summary>
    public void LoadDraft(SpellDefinition spell)
    {
        draft.LoadFromSpellDefinition(spell);
        forms.PopulateDraftMetadata(draft);
    }

    /// <summary>Computes the 25-entry allowed-effect mask for the current draft.</summary>
    public bool[] GetAllowedEffects() => forms.GetAllowedEffects(draft);

    /// <summary>Returns whether <paramref name="effectType"/> can be added to the active draft.</summary>
    public bool CanAddEffect(int effectType) =>
        (uint)effectType < SpellmakerCostRules.TotalEffectTypes && draft.HasFreeSlot && GetAllowedEffects()[effectType];

    /// <summary>Returns all 25 Spellmaker effect descriptors with live compatibility flags.</summary>
    public List<SpellmakerEffectOption> GetEffectOptions() => forms.GetEffectOptions(draft);

    /// <summary>Returns the unpacked kind sub-option labels for <paramref name="effectType"/>.</summary>
    public IReadOnlyList<string> GetKindOptions(int effectType) => forms.GetKindOptions(effectType);

    /// <summary>Returns the unpacked sub-kind labels for <paramref name="effectType"/> and <paramref name="kindIndex"/>.</summary>
    public IReadOnlyList<string> GetSubKindOptions(int effectType, byte kindIndex) =>
        forms.GetSubKindOptions(effectType, kindIndex);

    /// <summary>Adds a compatible effect into the next free slot (0..2) and initializes its form defaults.</summary>
    public bool TryAddEffect(int effectType, byte kind, byte subKind, out int slotIndex)
    {
        slotIndex = -1;

        if (!CanAddEffect(effectType))
            return false;

        var slot = draft.FindFreeEffectSlot();

        if (slot < 0)
            return false;

        draft.ActiveSlot = slot;
        draft.ZeroSlotParameters(slot);
        draft.SetEffectId(slot, (byte)effectType);
        draft.SetEffectKind(slot, kind);
        draft.SetEffectSubKind(slot, forms.PackSubKindByte(effectType, kind, subKind));

        var form = forms.ResolveAndStoreSlotMetadata(draft, slot);
        SpellmakerCostRules.ClampSlotParametersToForm(draft, slot, form);
        pricing.EvaluateSlotEffectCost(draft, slot);
        forms.UpdateElementRequirement(draft);
        EnforceLowestTarget();

        slotIndex = slot;
        return true;
    }

    /// <summary>Removes the effect from <paramref name="slotIndex"/> (0..2).</summary>
    public bool RemoveEffectSlot(int slotIndex)
    {
        if ((uint)slotIndex >= SpellmakerCostRules.MaxEffectSlots || draft.GetEffectId(slotIndex) == SpellmakerDraft.EmptySlot)
            return false;

        var wasLast = draft.ActiveEffectCount == 1;
        draft.EffectCosts[slotIndex] = 0;
        draft.LowestTargets[slotIndex] = 0;
        draft.SlotFormIndices[slotIndex] = -1;
        draft.SlotFormBytes[slotIndex] = 0;
        draft.SetEffectId(slotIndex, SpellmakerDraft.EmptySlot);
        draft.SetEffectKind(slotIndex, SpellmakerDraft.EmptySlot);
        draft.SetEffectSubKind(slotIndex, SpellmakerDraft.EmptySlot);
        draft.ZeroSlotParameters(slotIndex);

        if (wasLast)
            draft.TargetType = SpellmakerTargetType.Self;

        forms.UpdateElementRequirement(draft);
        EnforceLowestTarget();
        return true;
    }

    /// <summary>Returns the complete <see cref="SpellmakerFormDescriptor"/> for active effect slot <paramref name="slotIndex"/>.</summary>
    public SpellmakerFormDescriptor GetSlotFormDescriptor(int slotIndex) =>
        forms.ResolveSlotFormDescriptor(draft, slotIndex);

    /// <summary>Steps a numeric control up or down, or toggles a checkbox control, enforcing paired min/max bounds.</summary>
    public bool StepFormControl(int slotIndex, int controlIndex, int direction)
    {
        if ((uint)slotIndex >= SpellmakerCostRules.MaxEffectSlots || draft.GetEffectId(slotIndex) == SpellmakerDraft.EmptySlot)
            return false;

        var form = forms.ResolveSlotFormDescriptor(draft, slotIndex);

        if ((uint)controlIndex >= (uint)form.Controls.Count)
            return false;

        var ctrl = form.Controls[controlIndex];
        var current = draft.ReadSlotWord(slotIndex, ctrl.FieldOffset);
        ushort next;

        if (ctrl.IsCheckbox)
        {
            next = SpellmakerCostRules.ToggleFormCheckboxBit(current, ctrl.MaxOrMask, ctrl.LinkWord);
        }
        else
        {
            var step = direction < 0 ? (ushort)(0u - ctrl.Step) : ctrl.Step;
            next = (ushort)(current + step);

            if ((short)next < ctrl.MinOrKind || (short)next > (short)ctrl.MaxOrMask)
                return false;

            SyncLinkedControl(slotIndex, controlIndex, form, ctrl, next);
        }

        draft.WriteSlotWord(slotIndex, ctrl.FieldOffset, next);
        pricing.EvaluateSlotEffectCost(draft, slotIndex);
        return true;
    }

    /// <summary>Sets base min/max magnitudes on <paramref name="slotIndex"/>, clamping to form bounds and recomputing cost.</summary>
    public bool SetSlotBaseRange(int slotIndex, ushort baseMin, ushort baseMax)
    {
        if ((uint)slotIndex >= SpellmakerCostRules.MaxEffectSlots || draft.GetEffectId(slotIndex) == SpellmakerDraft.EmptySlot)
            return false;

        draft.SetBaseMin(slotIndex, baseMin);
        draft.SetBaseMax(slotIndex, baseMax);
        var form = forms.ResolveSlotFormDescriptor(draft, slotIndex);
        SpellmakerCostRules.ClampSlotParametersToForm(draft, slotIndex, form);
        pricing.EvaluateSlotEffectCost(draft, slotIndex);
        return true;
    }

    /// <summary>Updates element requirement from active effects; returns true when no element is required.</summary>
    public bool UpdateElementRequirement() => forms.UpdateElementRequirement(draft);

    /// <summary>Returns whether at least one active effect requires selecting an element.</summary>
    public bool IsElementRequired() => !forms.UpdateElementRequirement(draft);

    /// <summary>Returns the selectable <see cref="SpellmakerElement"/> options for the current draft.</summary>
    public IReadOnlyList<(SpellmakerElement Element, string Name)> GetElementOptions() => forms.GetElementOptions(draft);

    /// <summary>Sets the draft's elemental school when an element is required.</summary>
    public bool TrySetElement(SpellmakerElement element)
    {
        if (forms.UpdateElementRequirement(draft))
            return element == SpellmakerElement.None;

        if ((byte)element >= SpellmakerCostRules.SelectableElementCount)
            return false;

        draft.Element = element;
        return true;
    }

    /// <summary>Returns the selectable <see cref="SpellmakerTargetType"/> options allowed by active effects.</summary>
    public IReadOnlyList<(SpellmakerTargetType TargetType, string Name)> GetTargetOptions() => forms.GetTargetOptions(draft);

    /// <summary>Sets the draft's target delivery mode if permitted by active effects.</summary>
    public bool TrySetTargetType(SpellmakerTargetType targetType)
    {
        var (lowest, isFixed) = SpellmakerCostRules.ComputeLowestTarget(draft);

        if (isFixed || (byte)targetType >= SpellmakerCostRules.TargetModeCount || (byte)targetType < lowest)
            return false;

        draft.TargetType = targetType;
        return true;
    }

    /// <summary>Evaluates and stores the raw 16-bit effect cost for <paramref name="slotIndex"/>.</summary>
    public ushort? EvaluateSlotEffectCost(int slotIndex) => pricing.EvaluateSlotEffectCost(draft, slotIndex);

    /// <summary>Computes the displayed form cost for <paramref name="slotIndex"/> including class discount/surcharge.</summary>
    public ushort ComputeDisplayedSlotCost(int slotIndex) => pricing.ComputeDisplayedSlotCost(draft, slotIndex);

    /// <summary>Computes SP casting cost and gold inscription price using classic overflow rules.</summary>
    public SpellmakerCostSummary? ComputeCostSummary() => pricing.ComputeCostSummary(draft, false);

    /// <summary>Computes SP casting cost and gold inscription price for the current draft.</summary>
    public SpellmakerCostSummary? ComputeCostSummary(bool fixSpellCostOverflow) =>
        pricing.ComputeCostSummary(draft, fixSpellCostOverflow);

    /// <summary>Sets the custom spell name (clamped to 32 ASCII characters).</summary>
    public void SetSpellName(string name) => draft.Name = name;

    /// <summary>Validates whether the current draft can be purchased using classic overflow rules.</summary>
    public bool CanPurchaseSpell(out string reason, out SpellmakerPurchaseStatus status) =>
        pricing.CanPurchaseSpell(draft, false, out reason, out status);

    /// <summary>Validates whether the current draft can be purchased and inscribed.</summary>
    public bool CanPurchaseSpell(bool fixSpellCostOverflow, out string reason, out SpellmakerPurchaseStatus status) =>
        pricing.CanPurchaseSpell(draft, fixSpellCostOverflow, out reason, out status);

    /// <summary>Purchases and inscribes the drafted custom spell using classic overflow rules.</summary>
    public SpellmakerPurchaseResult CommitCraftedSpell() => pricing.CommitCraftedSpell(draft, false);

    /// <summary>Purchases and inscribes the drafted custom spell into the player's spellbook.</summary>
    public SpellmakerPurchaseResult CommitCraftedSpell(bool fixSpellCostOverflow) =>
        pricing.CommitCraftedSpell(draft, fixSpellCostOverflow);

    /// <summary>Formats the full display name of effect slot <paramref name="slotIndex"/>.</summary>
    public string FormatEffectName(int slotIndex) => formatter.FormatEffectName(draft, slotIndex);

    /// <summary>Formats the expanded description lines of effect slot <paramref name="slotIndex"/>.</summary>
    public IReadOnlyList<string> FormatEffectDescription(int slotIndex) => formatter.FormatEffectDescription(draft, slotIndex);

    private void SyncLinkedControl(
        int slotIndex,
        int controlIndex,
        SpellmakerFormDescriptor form,
        SpellmakerControlDescriptor ctrl,
        ushort next)
    {
        if (ctrl.LinkWord == 0)
            return;

        var otherIdx = controlIndex + ctrl.LinkWord;

        if ((uint)otherIdx >= (uint)form.Controls.Count)
            return;

        var other = form.Controls[otherIdx];
        var otherVal = (short)draft.ReadSlotWord(slotIndex, other.FieldOffset);

        if ((ctrl.LinkWord >= 0 && (short)next >= otherVal) || (ctrl.LinkWord < 0 && (short)next < otherVal))
            draft.WriteSlotWord(slotIndex, other.FieldOffset, next);
    }

    private void EnforceLowestTarget()
    {
        var (lowest, isFixed) = SpellmakerCostRules.ComputeLowestTarget(draft);

        if (!isFixed && (byte)lowest > (byte)draft.TargetType)
            draft.TargetType = (SpellmakerTargetType)(byte)lowest;
    }
}
