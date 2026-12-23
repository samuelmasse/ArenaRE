namespace ArenaRE;

/// <summary>Formats Spellmaker effect display names and expands <c>SPELLMKR.TXT</c> description lines.</summary>
[World]
public class WorldSpellmakerFormatter(AppArenaContent content)
{
    private string? cachedSpellmkrText;

    private SpellmakerCatalog SpellmakerTables => content.Catalog.Tables.Domains.WorldDomain.Spellmaker;

    /// <summary>Formats the full display name (effect + kind + sub-kind) for <paramref name="slotIndex"/>.</summary>
    public string FormatEffectName(SpellmakerDraft draft, int slotIndex)
    {
        if ((uint)slotIndex >= SpellmakerCostRules.MaxEffectSlots)
            return string.Empty;

        var effectId = draft.GetEffectId(slotIndex);

        if (effectId == SpellmakerDraft.EmptySlot || effectId >= SpellmakerCostRules.TotalEffectTypes)
            return string.Empty;

        var tables = SpellmakerTables;
        var baseName = content.Catalog.Tables.Magic.SpellmakerEffectNames[effectId];
        var spec = tables.Effects[effectId];

        if (spec.KindListKind == SpellmakerKindListKind.None)
            return baseName;

        var kind = draft.GetEffectKind(slotIndex);
        var kindName = kind < spec.KindNames.Length ? spec.KindNames[kind] : string.Empty;
        var sb = new StringBuilder(baseName.Length + kindName.Length + 24);
        sb.Append(baseName);

        if (!string.IsNullOrEmpty(kindName))
            sb.Append(' ').Append(kindName);

        var subIdx = draft.GetEffectSubKind(slotIndex) & 0x0F;
        var subList = ResolveSubKindList(tables, spec.KindListKind, kind, subIdx);

        if (subList != null && subIdx < subList.Length && !string.IsNullOrEmpty(subList[subIdx]))
            sb.Append(' ').Append(subList[subIdx]);

        return sb.ToString();
    }

    /// <summary>Formats the expanded <c>SPELLMKR.TXT</c> description lines for <paramref name="slotIndex"/>.</summary>
    public IReadOnlyList<string> FormatEffectDescription(SpellmakerDraft draft, int slotIndex) =>
        FormatEffectDescription(draft, slotIndex, 0);

    /// <summary>Formats expanded <c>SPELLMKR.TXT</c> description lines for <paramref name="slotIndex"/>.</summary>
    public IReadOnlyList<string> FormatEffectDescription(SpellmakerDraft draft, int slotIndex, ushort descParamA)
    {
        if ((uint)slotIndex >= SpellmakerCostRules.MaxEffectSlots || !content.IsLoaded)
            return [];

        var effectId = draft.GetEffectId(slotIndex);

        if (effectId == SpellmakerDraft.EmptySlot || effectId >= SpellmakerCostRules.TotalEffectTypes)
            return [];

        var spec = SpellmakerTables.Effects[effectId];
        var kind = draft.GetEffectKind(slotIndex);
        var descId = spec.DescIdsByKind.Length == 1
            ? spec.DescIdsByKind[0]
            : spec.DescIdsByKind[Math.Clamp((int)kind, 0, spec.DescIdsByKind.Length - 1)];

        var rawText = LoadSpellmkrText();

        if (string.IsNullOrEmpty(rawText))
            return [];

        var entry = ExtractSpellmkrEntry(rawText, descId);

        if (string.IsNullOrEmpty(entry))
            return [];

        var expanded = ExpandSpellmkrTemplate(draft, entry, slotIndex, descParamA);
        return expanded.Split('$', StringSplitOptions.RemoveEmptyEntries);
    }

    private static string[]? ResolveSubKindList(
        SpellmakerCatalog tables,
        SpellmakerKindListKind kindListKind,
        byte kind,
        int subIdx)
    {
        if (kindListKind == SpellmakerKindListKind.SpecialA)
            return subIdx == 2 ? tables.SubKindList8 : null;

        if (kindListKind == SpellmakerKindListKind.SpecialB)
            return kind == 0 ? tables.SubKindList8 : tables.SubKindList3;

        return null;
    }

    private string LoadSpellmkrText()
    {
        if (cachedSpellmkrText != null)
            return cachedSpellmkrText;

        if (!content.IsLoaded)
            return string.Empty;

        var fileName = SpellmakerTables.Strings.Desc.TextFilename;

        if (string.IsNullOrEmpty(fileName) || !content.Archive.TryReadAllBytes(fileName, out var raw))
            return string.Empty;

        cachedSpellmkrText = Encoding.ASCII.GetString(raw);
        return cachedSpellmkrText;
    }

    private static string ExtractSpellmkrEntry(string text, int descId)
    {
        var pos = 0;

        while (pos < text.Length)
        {
            var hash = text.IndexOf('#', pos);

            if (hash < 0 || hash + 3 >= text.Length)
                return string.Empty;

            var idSpan = text.AsSpan(hash + 1, 2);

            if (int.TryParse(idSpan, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) && parsed == descId)
            {
                var bodyStart = hash + 3;

                if (bodyStart < text.Length && text[bodyStart] == '\r')
                    bodyStart++;
                if (bodyStart < text.Length && text[bodyStart] == '\n')
                    bodyStart++;

                var nextHash = text.IndexOf('#', bodyStart);
                return nextHash >= 0 ? text[bodyStart..nextHash] : text[bodyStart..];
            }

            pos = hash + 3;
        }

        return string.Empty;
    }

    private string ExpandSpellmkrTemplate(SpellmakerDraft draft, string template, int slotIndex, ushort descParamA)
    {
        var descStrings = SpellmakerTables.Strings.Desc;
        var sb = new StringBuilder(template.Length + 32);

        for (var i = 0; i < template.Length; i++)
        {
            var ch = template[i];

            if (ch == '\r')
                continue;

            if (ch == '\n')
            {
                sb.Append('$');
                continue;
            }

            if (ch != '%' || i + 1 >= template.Length)
            {
                sb.Append(ch);
                continue;
            }

            var spec = template[++i];

            if (spec == 'b' && (draft.Flags & 0x0100) == 0)
            {
                while (i + 1 < template.Length && template[i + 1] == '\r')
                    i++;

                if (i + 1 < template.Length && template[i + 1] is not ('%' or '#' or '\n'))
                    i++;

                continue;
            }

            AppendTemplateToken(sb, draft, descStrings, spec, slotIndex, descParamA);
        }

        return sb.ToString();
    }

    private void AppendTemplateToken(
        StringBuilder sb,
        SpellmakerDraft draft,
        SpellmakerDescStrings descStrings,
        char spec,
        int slotIndex,
        ushort descParamA)
    {
        if (spec == '%')
            sb.Append('%');
        else if (spec is >= '0' and <= '5')
            sb.Append((short)draft.ReadSlotWord(slotIndex, (ushort)((spec - '0') * 6)));
        else if (spec == 'a')
            sb.Append((short)descParamA);
        else if (spec == 'b')
        {
            if ((draft.Flags & 0x0100) != 0)
                sb.Append(descStrings.Flag100Set);
        }
        else if (spec == 'c')
            sb.Append(ResolveDescriptionKindString(draft, slotIndex));
        else if (spec == 'e')
            sb.Append((draft.Flags & 0x0040) != 0 ? descStrings.Flag40Set : descStrings.Flag40Clear);
        else
            sb.Append((draft.Flags & 0x0080) != 0 ? descStrings.Flag80Set : descStrings.Flag80Clear);
    }

    private string ResolveDescriptionKindString(SpellmakerDraft draft, int slotIndex)
    {
        var tables = SpellmakerTables;
        var effectId = draft.GetEffectId(slotIndex);
        var spec = tables.Effects[effectId];
        var kind = draft.GetEffectKind(slotIndex);

        if ((spec.KindListKind == SpellmakerKindListKind.SpecialA && kind == 2)
            || spec.KindListKind == SpellmakerKindListKind.SpecialB)
        {
            var subByte = draft.GetEffectSubKind(slotIndex);
            var itemIdx = subByte & 0x0F;
            var listTag = (subByte >> 4) & 0x0F;
            var list = listTag switch
            {
                2 => tables.SpecialAKindList,
                3 => tables.SubKindList3,
                _ => tables.SubKindList8,
            };
            return itemIdx < list.Length ? list[itemIdx] : string.Empty;
        }

        return kind < spec.KindNames.Length ? spec.KindNames[kind] : string.Empty;
    }
}
