namespace ArenaRE;

/// <summary>Unpacks Spellmaker visual forms, effect compatibility rules, and target/element options.</summary>
[World]
public class WorldSpellmakerForms(AppArenaContent content)
{
    private SpellmakerCatalog SpellmakerTables => content.Catalog.Tables.Domains.WorldDomain.Spellmaker;

    /// <summary>Computes the 25-entry allowed-effect mask for <paramref name="draft"/> from the 25x25 compatibility matrix.</summary>
    public bool[] GetAllowedEffects(SpellmakerDraft draft)
    {
        var allowed = new bool[SpellmakerCostRules.TotalEffectTypes];

        for (var i = 0; i < SpellmakerCostRules.TotalEffectTypes; i++)
            allowed[i] = SpellmakerCostRules.IsCraftableEffect(i);

        if (!content.IsLoaded)
            return allowed;

        var matrix = content.Catalog.Tables.Magic.SpellmakerCompatMatrix;

        if (matrix.Length < SpellmakerCostRules.TotalEffectTypes * SpellmakerCostRules.TotalEffectTypes)
            return allowed;

        for (var slot = 0; slot < SpellmakerCostRules.MaxEffectSlots; slot++)
        {
            var effectId = draft.GetEffectId(slot);

            if (effectId == SpellmakerDraft.EmptySlot || effectId >= SpellmakerCostRules.TotalEffectTypes)
                continue;

            var rowOff = effectId * SpellmakerCostRules.TotalEffectTypes;

            for (var idx = 0; idx < SpellmakerCostRules.TotalEffectTypes; idx++)
                allowed[idx] &= matrix[rowOff + idx] != 0;
        }

        return allowed;
    }

    /// <summary>Returns all 25 Spellmaker effect descriptors with live compatibility flags and kind lists.</summary>
    public List<SpellmakerEffectOption> GetEffectOptions(SpellmakerDraft draft)
    {
        var allowed = GetAllowedEffects(draft);
        var magic = content.Catalog.Tables.Magic;
        var list = new List<SpellmakerEffectOption>(SpellmakerCostRules.TotalEffectTypes);

        for (var id = 0; id < SpellmakerCostRules.TotalEffectTypes; id++)
        {
            var name = magic.SpellmakerEffectNames[id];
            var takesElement = magic.EffectTakesElement[id] != 0;
            list.Add(new(
                id,
                name,
                SpellmakerCostRules.IsCraftableEffect(id),
                allowed[id] && draft.HasFreeSlot,
                takesElement,
                GetKindOptions(id)));
        }

        return list;
    }

    /// <summary>Returns the unpacked kind sub-option labels for <paramref name="effectType"/>.</summary>
    public IReadOnlyList<string> GetKindOptions(int effectType)
    {
        if ((uint)effectType >= SpellmakerCostRules.TotalEffectTypes || !content.IsLoaded)
            return [];

        return SpellmakerTables.Effects[effectType].KindNames;
    }

    /// <summary>Returns the unpacked sub-kind labels for <paramref name="effectType"/> and <paramref name="kindIndex"/>.</summary>
    public IReadOnlyList<string> GetSubKindOptions(int effectType, byte kindIndex)
    {
        if ((uint)effectType >= SpellmakerCostRules.TotalEffectTypes || !content.IsLoaded)
            return [];

        var tables = SpellmakerTables;
        var kindListKind = tables.Effects[effectType].KindListKind;

        if (kindListKind == SpellmakerKindListKind.SpecialA)
            return kindIndex == 2 ? tables.SubKindList8 : [];

        if (kindListKind == SpellmakerKindListKind.SpecialB)
            return kindIndex == 0 ? tables.SubKindList8 : tables.SubKindList3;

        return [];
    }

    /// <summary>Unpacks the <see cref="SpellmakerFormDescriptor"/> for any of Arena's 17 visual forms (0..16).</summary>
    public SpellmakerFormDescriptor GetFormDescriptor(int formIndex)
    {
        var clamped = Math.Clamp(formIndex, 0, SpellmakerCostRules.VisualFormCount - 1);
        byte rawFormByte = clamped switch
        {
            15 => 0x84,
            16 => 0x86,
            _ => (byte)(clamped + 1),
        };
        return ReadFormDescriptor(clamped, rawFormByte, 1, 1, 1, 0);
    }

    /// <summary>Resolves the active form descriptor for <paramref name="slotIndex"/> in <paramref name="draft"/>.</summary>
    public SpellmakerFormDescriptor ResolveSlotFormDescriptor(SpellmakerDraft draft, int slotIndex)
    {
        var effectId = draft.GetEffectId(slotIndex);

        if (effectId == SpellmakerDraft.EmptySlot || effectId >= SpellmakerCostRules.TotalEffectTypes || !content.IsLoaded)
            return CreateEmptyFormDescriptor();

        var spec = SpellmakerTables.Effects[effectId];
        var kind = draft.GetEffectKind(slotIndex);
        var factorTriple = spec.CostFactorsByKind.Length == 1
            ? spec.CostFactorsByKind[0]
            : spec.CostFactorsByKind[Math.Clamp((int)kind, 0, spec.CostFactorsByKind.Length - 1)];
        var lowestTarget = spec.LowestTargetByAltByte.Length == 0
            ? spec.LowestTargetDirect
            : spec.LowestTargetByAltByte[Math.Clamp((int)draft.RawRecord[3 + slotIndex], 0, spec.LowestTargetByAltByte.Length - 1)];
        var formByte = spec.FormBytesByKind.Length == 0
            ? spec.FormByteDirect
            : spec.FormBytesByKind[Math.Clamp((int)kind, 0, spec.FormBytesByKind.Length - 1)];

        var formNum = (int)formByte;

        if ((formByte & 0b1000_0000) != 0)
        {
            formNum = formByte & 0b0111_1111;

            if (formNum == 4)
                formNum = 0x10;
            else if (formNum == 6)
                formNum = 0x11;
        }

        var formIndex = Math.Clamp(formNum - 1, 0, SpellmakerCostRules.VisualFormCount - 1);
        return ReadFormDescriptor(formIndex, formByte, factorTriple.X, factorTriple.Y, factorTriple.Z, lowestTarget);
    }

    /// <summary>Resolves and stores slot form metadata, costs, and element requirements for a loaded <paramref name="draft"/>.</summary>
    public void PopulateDraftMetadata(SpellmakerDraft draft)
    {
        for (var s = 0; s < SpellmakerCostRules.MaxEffectSlots; s++)
        {
            if (draft.GetEffectId(s) == SpellmakerDraft.EmptySlot)
                continue;

            var form = ResolveAndStoreSlotMetadata(draft, s);
            var cost = SpellmakerCostRules.EvaluateEffectCost(draft, s, form.Cost);

            if (cost.HasValue)
                draft.EffectCosts[s] = cost.Value;
        }

        UpdateElementRequirement(draft);
    }

    /// <summary>Resolves form metadata for <paramref name="slotIndex"/> and writes it into <paramref name="draft"/>.</summary>
    public SpellmakerFormDescriptor ResolveAndStoreSlotMetadata(SpellmakerDraft draft, int slotIndex)
    {
        var form = ResolveSlotFormDescriptor(draft, slotIndex);
        draft.LowestTargets[slotIndex] = form.LowestTarget;
        draft.SlotFormIndices[slotIndex] = form.FormIndex;
        draft.SlotFormBytes[slotIndex] = form.RawFormByte;
        return form;
    }

    /// <summary>Updates <see cref="SpellmakerDraft.Element"/> from active effects; returns true when no element is required.</summary>
    public bool UpdateElementRequirement(SpellmakerDraft draft)
    {
        var takesTable = content.IsLoaded ? content.Catalog.Tables.Magic.EffectTakesElement : null;

        for (var slot = 0; slot < SpellmakerCostRules.MaxEffectSlots; slot++)
        {
            var effectId = draft.GetEffectId(slot);

            if (effectId == SpellmakerDraft.EmptySlot || effectId >= SpellmakerCostRules.TotalEffectTypes)
                continue;

            if (takesTable != null && takesTable[effectId] != 0)
            {
                if (draft.Element == SpellmakerElement.None)
                    draft.Element = SpellmakerElement.Magic;

                return false;
            }
        }

        draft.Element = SpellmakerElement.None;
        return true;
    }

    /// <summary>Returns the selectable <see cref="SpellmakerElement"/> options for <paramref name="draft"/>.</summary>
    public IReadOnlyList<(SpellmakerElement Element, string Name)> GetElementOptions(SpellmakerDraft draft)
    {
        var names = content.IsLoaded ? content.Catalog.Tables.Magic.SpellmakerElementNames : null;

        if (UpdateElementRequirement(draft))
        {
            var noneName = names != null && names.Length > 5 ? names[5] : "None";
            return [(SpellmakerElement.None, noneName)];
        }

        var list = new List<(SpellmakerElement, string)>(SpellmakerCostRules.SelectableElementCount);

        for (var i = 0; i < SpellmakerCostRules.SelectableElementCount; i++)
        {
            var elem = (SpellmakerElement)i;
            var name = names != null && i < names.Length ? names[i] : elem.ToString();
            list.Add((elem, name));
        }

        return list;
    }

    /// <summary>Returns the selectable <see cref="SpellmakerTargetType"/> options allowed by <paramref name="draft"/>.</summary>
    public IReadOnlyList<(SpellmakerTargetType TargetType, string Name)> GetTargetOptions(SpellmakerDraft draft)
    {
        var (lowest, isFixed) = SpellmakerCostRules.ComputeLowestTarget(draft);
        var names = content.IsLoaded ? content.Catalog.Tables.Magic.SpellmakerTargetNames : null;

        if (isFixed)
        {
            var cur = draft.TargetType;
            var curName = names != null && (int)cur < names.Length ? names[(int)cur] : cur.ToString();
            return [(cur, curName)];
        }

        var list = new List<(SpellmakerTargetType, string)>(SpellmakerCostRules.TargetModeCount);

        for (var t = (int)lowest; t < SpellmakerCostRules.TargetModeCount; t++)
        {
            var tt = (SpellmakerTargetType)t;
            var name = names != null && t < names.Length ? names[t] : tt.ToString();
            list.Add((tt, name));
        }

        return list;
    }

    /// <summary>Packs sub-kind list tag and item index into the spell record parameter byte.</summary>
    public byte PackSubKindByte(int effectType, byte kindIndex, byte subPick)
    {
        if (!content.IsLoaded)
            return subPick;

        var kindListKind = SpellmakerTables.Effects[effectType].KindListKind;
        byte subCount = 0;

        if (kindListKind == SpellmakerKindListKind.SpecialA && kindIndex == 2)
            subCount = 8;
        else if (kindListKind == SpellmakerKindListKind.SpecialB)
            subCount = kindIndex == 0 ? (byte)8 : (byte)3;

        return subCount == 0 ? subPick : (byte)((subPick & 0x0F) | ((subCount & 0x0F) << 4));
    }

    private SpellmakerFormDescriptor ReadFormDescriptor(
        int formIndex,
        byte rawFormByte,
        ushort factor0,
        ushort factor1,
        ushort factor2,
        ushort lowestTarget)
    {
        var iconIdx = rawFormByte & 0b0111_1111;
        var tables = SpellmakerTables;
        var fmt = (rawFormByte & 0b1000_0000) != 0 ? tables.Strings.Desc.FormImgFmtAlt : tables.Strings.Desc.FormImgFmtPlain;
        var picName = SpellmakerCostRules.FormatSingleNumberPattern(fmt, iconIdx);
        var template = tables.Forms[formIndex];
        var controls = new List<SpellmakerControlDescriptor>(template.Controls.Length);

        for (var idx = 0; idx < template.Controls.Length; idx++)
        {
            var c = template.Controls[idx];
            controls.Add(new(c.Index, c.CtrlPos, c.ValPos, c.MinOrKind, c.MaxOrMask, c.FieldOffset, c.LinkWord, c.Step));
        }

        var costSpec = new SpellmakerFormCostSpec(template.CostFnAddress, factor0, factor1, factor2);
        return new(formIndex, formIndex + 1, iconIdx, rawFormByte, picName, costSpec, lowestTarget, controls);
    }

    private static SpellmakerFormDescriptor CreateEmptyFormDescriptor() =>
        new(-1, 0, 0, 0, string.Empty, default, 0, []);
}
