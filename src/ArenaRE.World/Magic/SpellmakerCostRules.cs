namespace ArenaRE;

/// <summary>Pure classic Arena Spellmaker constants, 14 effect cost formulas, and control clamping rules.</summary>
public static class SpellmakerCostRules
{
    /// <summary>Total number of Spellmaker effect type indices (25; 22 craftable).</summary>
    public const int TotalEffectTypes = MagicTables.SpellmakerEffectCount;

    /// <summary>Number of craftable effect types in Arena's Spellmaker (22).</summary>
    public const int CraftableEffectCount = 22;

    /// <summary>Maximum number of simultaneous effects per custom spell (3).</summary>
    public const int MaxEffectSlots = SpellmakerDraft.MaxEffectSlots;

    /// <summary>Total number of visual Spellmaker form descriptors (17).</summary>
    public const int VisualFormCount = 17;

    /// <summary>Maximum number of player-crafted custom spells (32).</summary>
    public const int MaxCustomSpellSlots = 32;

    /// <summary>Number of target delivery modes (5).</summary>
    public const int TargetModeCount = 5;

    /// <summary>Number of selectable elemental schools when an effect requires an element (5).</summary>
    public const int SelectableElementCount = 5;

    /// <summary>Class byte for Healer.</summary>
    public const byte ClassByteHealer = 0x24;

    /// <summary>Class byte for Mage.</summary>
    public const byte ClassByteMage = 0x22;

    /// <summary>Class byte for Nightblade.</summary>
    public const byte ClassByteNightblade = 0xE5;

    /// <summary>Returns whether <paramref name="effectType"/> is one of the 22 craftable Spellmaker effects.</summary>
    public static bool IsCraftableEffect(int effectType) =>
        effectType is >= 0 and < TotalEffectTypes && effectType is not (7 or 8 or 14);

    /// <summary>Toggles a form checkbox bit: sets <paramref name="bitMask"/> when <paramref name="linkOffset"/> &lt; 0.</summary>
    public static ushort ToggleFormCheckboxBit(ushort currentValue, ushort bitMask, short linkOffset) =>
        linkOffset < 0
            ? (ushort)(currentValue | bitMask)
            : (ushort)(currentValue & ~bitMask);

    /// <summary>Computes the lowest selectable target mode across active effects in <paramref name="draft"/>.</summary>
    public static (ushort LowestTarget, bool IsFixedNone) ComputeLowestTarget(SpellmakerDraft draft)
    {
        ushort lastNoneFlag = 0;
        ushort maxLowest = 0;

        for (var slot = 0; slot < MaxEffectSlots; slot++)
        {
            if (draft.GetEffectId(slot) == SpellmakerDraft.EmptySlot)
                continue;

            var slotLowest = draft.LowestTargets[slot];
            lastNoneFlag = slotLowest == 0xFFFF ? (ushort)0xFFFF : (ushort)0;

            if (maxLowest < slotLowest)
                maxLowest = slotLowest;
        }

        return lastNoneFlag != 0 ? ((ushort)0, true) : (maxLowest, false);
    }

    /// <summary>Computes the cumulative target-range step surcharge across active effects.</summary>
    public static ushort ComputeTargetSteps(SpellmakerDraft draft, ushort targetIndex)
    {
        ushort totalSteps = 0;

        for (var slot = 0; slot < MaxEffectSlots; slot++)
        {
            if (draft.GetEffectId(slot) == SpellmakerDraft.EmptySlot)
                continue;

            var slotLowest = draft.LowestTargets[slot];

            if (slotLowest == 0xFFFF)
                slotLowest = 0;

            totalSteps = (ushort)(totalSteps + (ushort)(targetIndex - slotLowest));
        }

        return totalSteps;
    }

    /// <summary>Clamps numeric fields of <paramref name="slotIndex"/> to <paramref name="form"/> bounds.</summary>
    public static void ClampSlotParametersToForm(SpellmakerDraft draft, int slotIndex, SpellmakerFormDescriptor form)
    {
        for (var i = 0; i < form.Controls.Count; i++)
        {
            var ctrl = form.Controls[i];

            if (ctrl.IsCheckbox)
                continue;

            var curVal = (short)draft.ReadSlotWord(slotIndex, ctrl.FieldOffset);

            if (curVal < ctrl.MinOrKind)
                draft.WriteSlotWord(slotIndex, ctrl.FieldOffset, (ushort)ctrl.MinOrKind);
            else if (curVal > (short)ctrl.MaxOrMask)
                draft.WriteSlotWord(slotIndex, ctrl.FieldOffset, ctrl.MaxOrMask);
        }

        for (var i = 0; i < form.Controls.Count; i++)
        {
            var ctrl = form.Controls[i];

            if (ctrl.IsCheckbox || ctrl.LinkWord <= 0)
                continue;

            var otherIdx = i + ctrl.LinkWord;

            if ((uint)otherIdx >= (uint)form.Controls.Count)
                continue;

            var other = form.Controls[otherIdx];
            var lo = (short)draft.ReadSlotWord(slotIndex, ctrl.FieldOffset);
            var hi = (short)draft.ReadSlotWord(slotIndex, other.FieldOffset);

            if (lo > hi)
                draft.WriteSlotWord(slotIndex, other.FieldOffset, (ushort)lo);
        }
    }

    /// <summary>Evaluates the raw 16-bit effect cost for <paramref name="slotIndex"/> using all 14 classic cost formulas.</summary>
    public static ushort? EvaluateEffectCost(SpellmakerDraft draft, int slotIndex, SpellmakerFormCostSpec spec) =>
        spec.CostFunctionId switch
        {
            0x6F9C => ComputeMidpoint(draft, slotIndex, spec.Factor0, spec.Factor1),
            0x6FA3 => AddScaledDuration(ComputeMidpoint(draft, slotIndex, spec.Factor0, spec.Factor1), draft, slotIndex, spec.Factor2),
            0x6FB4 or 0x704D => ComputeLinear(draft, slotIndex, spec.Factor0, spec.Factor1),
            0x6FBE => ComputeLinearDurRatio(draft, slotIndex, spec),
            0x6FDF => ComputeLinearDivPerLvlMin(draft, slotIndex, spec),
            0x6FEF => ComputeScaledDiv5(draft, slotIndex, spec.Factor0, spec.Factor1),
            0x6FF9 or 0x7065 => (ushort)(draft.ReadSlotWord(slotIndex, 0x00) * spec.Factor0),
            0x7006 => ComputeFlagDoubledLinear(draft, slotIndex, spec),
            0x7029 => DoubleIfPresent(ComputeLinear(draft, slotIndex, spec.Factor0, spec.Factor1)),
            0x7033 => ComputeFlagQuadLinear(draft, slotIndex, spec),
            0x7054 => AddScaledDuration(ComputeLinear(draft, slotIndex, spec.Factor0, spec.Factor1), draft, slotIndex, spec.Factor2),
            0x7072 => ComputeLinearPlusDurQuot(draft, slotIndex, spec),
            0x7088 => ComputeThreeTermTimer(draft, slotIndex, spec),
            _ => ComputeMidpoint(draft, slotIndex, spec.Factor0, spec.Factor1),
        };

    /// <summary>Replaces a single <c>%d</c>/<c>%u</c>-style format specifier with <paramref name="number"/>.</summary>
    public static string FormatSingleNumberPattern(string pattern, int number)
    {
        var idx = pattern.IndexOf('%', StringComparison.Ordinal);

        if (idx < 0 || idx + 1 >= pattern.Length)
            return pattern;

        return string.Concat(pattern.AsSpan(0, idx), number.ToString(CultureInfo.InvariantCulture), pattern.AsSpan(idx + 2));
    }

    private static ushort? AddScaledDuration(ushort? baseVal, SpellmakerDraft draft, int slot, ushort factor2) =>
        baseVal.HasValue ? (ushort)(baseVal.Value + (ushort)(draft.ReadSlotWord(slot, 0x1E) * factor2)) : null;

    private static ushort? DoubleIfPresent(ushort? val) =>
        val.HasValue ? (ushort)(val.Value + val.Value) : null;

    private static ushort? ComputeLinearDurRatio(SpellmakerDraft draft, int slot, SpellmakerFormCostSpec spec)
    {
        var lin = ComputeLinear(draft, slot, spec.Factor0, spec.Factor1);

        if (!lin.HasValue)
            return null;

        var durTerm = (ushort)((ushort)(draft.ReadSlotWord(slot, 0x1E) / 6u) * spec.Factor2);
        var sum = (ushort)(durTerm + lin.Value);
        return DivU32ByU16((uint)sum * draft.ReadSlotWord(slot, 0x0C), draft.ReadSlotWord(slot, 0x12));
    }

    private static ushort? ComputeLinearDivPerLvlMin(SpellmakerDraft draft, int slot, SpellmakerFormCostSpec spec)
    {
        var lin = ComputeLinear(draft, slot, spec.Factor0, spec.Factor1);
        return lin.HasValue
            ? DivU32ByU16((uint)lin.Value * draft.ReadSlotWord(slot, 0x1E), draft.ReadSlotWord(slot, 0x0C))
            : null;
    }

    private static ushort ComputeFlagDoubledLinear(SpellmakerDraft draft, int slot, SpellmakerFormCostSpec spec)
    {
        var part0 = (ushort)(draft.ReadSlotWord(slot, 0x00) * spec.Factor0);
        var part1 = (ushort)(draft.ReadSlotWord(slot, 0x1E) * spec.Factor1);
        var total = (ushort)(part0 + part1);
        return (draft.ReadSlotWord(slot, 0x27) & 0x0080u) != 0u ? (ushort)(total + total) : total;
    }

    private static ushort? ComputeFlagQuadLinear(SpellmakerDraft draft, int slot, SpellmakerFormCostSpec spec)
    {
        var lin = ComputeLinear(draft, slot, spec.Factor0, spec.Factor1);

        if (!lin.HasValue)
            return null;

        var adjusted = (draft.ReadSlotWord(slot, 0x27) & 0x0100u) == 0u ? (ushort)(lin.Value << 2) : lin.Value;
        return DivU32ByU16((uint)adjusted * draft.ReadSlotWord(slot, 0x1E), draft.ReadSlotWord(slot, 0x0C));
    }

    private static ushort? ComputeLinearPlusDurQuot(SpellmakerDraft draft, int slot, SpellmakerFormCostSpec spec)
    {
        var lin = ComputeLinear(draft, slot, spec.Factor0, spec.Factor1);
        var denom = draft.ReadSlotWord(slot, 0x0C);

        if (!lin.HasValue || denom == 0)
            return null;

        var extra = (ushort)((ushort)(draft.ReadSlotWord(slot, 0x1E) / denom) * spec.Factor2);
        return (ushort)(lin.Value + extra);
    }

    private static ushort ComputeThreeTermTimer(SpellmakerDraft draft, int slot, SpellmakerFormCostSpec spec)
    {
        var total = (ushort)(draft.ReadSlotWord(slot, 0x00) * spec.Factor0);
        var term1 = (ushort)((ushort)((ushort)(0x3Cu - draft.ReadSlotWord(slot, 0x06)) / 5u) * spec.Factor1);
        var term2 = (ushort)((ushort)(draft.ReadSlotWord(slot, 0x18) / 0x1Eu) * spec.Factor2);
        return (ushort)(total + term1 + term2);
    }

    private static ushort? ComputeMidpoint(SpellmakerDraft draft, int slot, ushort factor0, ushort factor1)
    {
        var avgBase = (ushort)((ushort)(draft.GetBaseMin(slot) + draft.GetBaseMax(slot)) >> 1);
        var avgPerLvl = (ushort)((ushort)(draft.GetPerLevelMin(slot) + draft.GetPerLevelMax(slot)) >> 1);
        var denom = draft.GetDivisor(slot);

        if (denom == 0)
            return null;

        var scaledTerm = (ushort)((ushort)(avgPerLvl / denom) * factor1);
        return (ushort)((ushort)(factor0 * avgBase) + scaledTerm);
    }

    private static ushort? ComputeLinear(SpellmakerDraft draft, int slot, ushort factor0, ushort factor1)
    {
        var baseTerm = (ushort)(draft.GetBaseMin(slot) * factor0);
        var denom = draft.GetDivisor(slot);

        if (denom == 0)
            return null;

        var prod = (uint)(ushort)(draft.GetBaseMax(slot) / denom) * factor1;
        return (ushort)((ushort)prod + baseTerm);
    }

    private static ushort? ComputeScaledDiv5(SpellmakerDraft draft, int slot, ushort factor0, ushort factor1)
    {
        var baseCost = (ushort)(draft.GetBaseMin(slot) * factor0);
        var durVal = draft.GetDuration(slot);
        var quot5 = (ushort)(durVal / 5u);

        if (quot5 > 0xFF)
            return null;

        var packedDiv5 = (ushort)(((durVal % 5u) << 8) | quot5);
        var sum = (ushort)((ushort)(packedDiv5 * factor1) + baseCost);
        return DivU32ByU16((uint)sum * draft.GetDivisor(slot), draft.GetBaseMax(slot));
    }

    private static ushort? DivU32ByU16(uint numerator, ushort divisor)
    {
        if (divisor == 0)
            return null;

        var quot = numerator / divisor;
        return quot > 0xFFFFu ? null : (ushort)quot;
    }
}
