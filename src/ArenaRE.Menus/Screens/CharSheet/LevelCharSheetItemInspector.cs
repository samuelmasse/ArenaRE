namespace ArenaRE;

/// <summary>Formats item, spell, quest inspection text and equipment/drop notice strings for the Character Sheet.</summary>
[Level]
public class LevelCharSheetItemInspector(
    AppArenaContent content,
    WorldSession session,
    LevelMagicSystem magic)
{
    /// <summary>Returns the inventory slot index of the <paramref name="n"/>-th occupied slot, or -1.</summary>
    public static int GetNthOccupiedSlot(ReadOnlySpan<InventoryItem> inv, int n)
    {
        var seen = 0;

        for (var i = 0; i < inv.Length; i++)
        {
            if (!inv[i].IsOccupied)
                continue;

            if (seen == n)
                return i;

            seen++;
        }

        return -1;
    }

    /// <summary>Builds the classic bottom-panel inspection description for a Page 2 equipment or quest row.</summary>
    public string? InspectEquipmentRow(
        int selectedRow,
        IReadOnlyList<CharSheetQuestLine> lines,
        out bool isPlainColor,
        out bool isSpecialPopup)
    {
        isPlainColor = false;
        isSpecialPopup = false;
        var p = session.Player;
        var occupiedCount = ItemQueryRules.CountOccupiedSlots(p.Pack.Inventory);

        if (selectedRow >= occupiedCount)
        {
            isPlainColor = true;
            return InspectQuestRow(selectedRow - occupiedCount, lines);
        }

        var slotIdx = GetNthOccupiedSlot(p.Pack.Inventory, selectedRow);

        if (slotIdx < 0)
            return null;

        var item = p.Pack.Inventory[slotIdx];
        isPlainColor = item.DosCategory is InventoryItem.DosCategoryArmor or InventoryItem.DosCategoryWeapon
            || (item.DosCategory == InventoryItem.DosCategoryStack && item.IsUnidentified);
        isSpecialPopup = item.IsArtifact;
        var tables = content.IsLoaded ? content.Catalog.Tables : default;
        var rawBuilt = magic.BuildItemDescription(slotIdx);

        if (isSpecialPopup)
            return BuildSpecialItemPopupText(in item, rawBuilt);

        var built = rawBuilt.TrimEnd('\r', '\n');
        return built.Length > 0 ? built : ItemNamingRules.GetDisplayName(item, tables);
    }

    private string BuildSpecialItemPopupText(in InventoryItem item, string rawBuilt)
    {
        var tables = content.IsLoaded ? content.Catalog.Tables : default;
        var prefix = rawBuilt.Length > 0
            ? (rawBuilt.EndsWith('\r') ? rawBuilt : rawBuilt + "\r")
            : ItemNamingRules.GetDisplayName(item, tables) + "\r";

        if (!content.IsLoaded)
            return prefix;

        if (!session.TextEngine.IsLoaded)
            session.TextEngine.Load();

        var questPieces = tables.Items.QuestPieceTable;
        var specialIdx = questPieces.Length;

        for (var i = 0; i < questPieces.Length; i++)
        {
            if (questPieces[i] == item.RawType)
            {
                specialIdx = i;
                break;
            }
        }

        var expanded = session.TextEngine.GetRandomExpandedText(0x01F9 + specialIdx, session.Rng);

        if (string.IsNullOrEmpty(expanded))
            return prefix;

        var wrapped = TextFormattingRules.WrapDosText(expanded, TextFormattingRules.DefaultWrapWidth);
        return prefix + wrapped;
    }

    /// <summary>Builds the full modal inspection description for the selected spell, quest line, or inventory item.</summary>
    public string? InspectRow(bool showSpells, int selectedRow, IReadOnlyList<CharSheetQuestLine> lines)
    {
        var p = session.Player;

        if (showSpells)
            return InspectSpellRow(p, selectedRow);

        var occupiedCount = ItemQueryRules.CountOccupiedSlots(p.Pack.Inventory);

        if (selectedRow >= occupiedCount)
            return InspectQuestRow(selectedRow - occupiedCount, lines);

        var slotIdx = GetNthOccupiedSlot(p.Pack.Inventory, selectedRow);

        if (slotIdx < 0)
            return null;

        return InspectInventorySlot(p.Pack.Inventory[slotIdx], slotIdx);
    }

    /// <summary>Formats the localized confirmation prompt for dropping <paramref name="item"/>.</summary>
    public string BuildDropConfirmPrompt(in InventoryItem item, bool itemWillBeLost)
    {
        if (itemWillBeLost)
        {
            var lostPrompt = content.IsLoaded ? content.Catalog.Tables.Domains.UiScreens.CharSheet.Messages.DropLostPrompt : string.Empty;
            return lostPrompt.Length > 0
                ? lostPrompt
                : "If you drop this item here, it will be lost forever. Drop it?";
        }

        var tables = content.IsLoaded ? content.Catalog.Tables : default;
        var name = ItemNamingRules.GetDisplayName(item, tables);
        var fmt = content.IsLoaded ? content.Catalog.Tables.Domains.UiScreens.CharSheet.Messages.DropItemConfirmFormat : string.Empty;
        return fmt.Length > 0 ? ReplaceFirst(fmt, "%s", name) : $"Drop {name}?";
    }

    /// <summary>Formats the class restriction message when <paramref name="cls"/> cannot equip <paramref name="item"/>.</summary>
    public string BuildCantUseMessage(in InventoryItem item, ClassDef cls, string fallback)
    {
        var messages = content.IsLoaded ? content.Catalog.Tables.Domains.UiScreens.CharSheet.Messages : (CharSheetMessages?)null;

        if (item.DosCategory >= InventoryItem.DosCategoryAccessory || item.Durability.Condition == 0)
        {
            var msg = messages?.CantUseHere ?? string.Empty;
            return msg.Length > 0 ? msg : fallback;
        }

        var className = cls.Index == 0x0A ? messages?.ThiefClassName ?? string.Empty : cls.Name;

        if (className.Length == 0)
            className = cls.Name;

        var fmt = messages?.CantUseFormat ?? string.Empty;
        return fmt.Length > 0 ? ReplaceFirst(fmt, "%s", className) : fallback;
    }

    /// <summary>Formats the already-wearing accessory clash message for <paramref name="item"/>.</summary>
    public string BuildAccessoryClashMessage(in InventoryItem item)
    {
        var itemTables = content.IsLoaded ? content.Catalog.Tables.Items : (ItemTables?)null;
        var baseType = Math.Max(0, itemTables.HasValue ? item.ResolveBaseType(itemTables.Value) : item.ResolveBaseType());
        var names = item.AccessoryKind != 0 ? itemTables?.BraceletAccessoryNames : itemTables?.RingAccessoryNames;
        var kindName = names != null && (uint)baseType < (uint)names.Length ? names[baseType] : string.Empty;

        if (kindName.Length == 0)
            kindName = "accessory";

        var fmt = content.IsLoaded ? content.Catalog.Tables.Domains.UiScreens.CharSheet.Messages.AccessoryClashFormat : string.Empty;
        return fmt.Length > 0 ? ReplaceFirst(fmt, "%s", kindName) : $"You are already wearing a {kindName}.";
    }

    /// <summary>Returns the localized "cannot use item here" message text.</summary>
    public string GetCantUseHereText()
    {
        var msg = content.IsLoaded ? content.Catalog.Tables.Domains.UiScreens.CharSheet.Messages.CantUseHere : string.Empty;
        return msg.Length > 0 ? msg : "You cannot use this item here.";
    }

    private string? InspectSpellRow(WorldPlayer p, int selectedRow)
    {
        if ((uint)selectedRow >= (uint)p.Pack.KnownSpellIds.Count)
            return null;

        var spellOpt = session.State.Archive.TryGetSpell(p.Pack.KnownSpellIds[selectedRow]);

        if (spellOpt == null)
            return null;

        var sp = spellOpt.Value;
        var targetLabel = sp.TargetType switch
        {
            0 => "Self",
            1 => "Touch",
            2 => "Ranged Target",
            3 => "Area at Range",
            4 => "Area around Caster",
            _ => $"Type {sp.TargetType}",
        };
        return $"{sp.Name}\rCost: {magic.GetCastingCost(sp)} SP\rTarget: {targetLabel}";
    }

    private string? InspectQuestRow(int qIdx, IReadOnlyList<CharSheetQuestLine> lines)
    {
        if ((uint)qIdx >= (uint)lines.Count)
            return null;

        if (lines[qIdx].IsStaffLine)
        {
            var fmt = content.IsLoaded ? content.Catalog.Tables.Domains.UiScreens.CharSheet.Extra.StaffDescFormat : string.Empty;
            var pieces = session.Quests.StaffPiecesCollected.ToString(CultureInfo.InvariantCulture);
            return fmt.Length > 0
                ? ReplaceFirst(fmt, "%d", pieces)
                : $"Staff of Chaos ({pieces} of {WorldQuests.TotalStaffPieces} pieces assembled).";
        }

        var desc = content.IsLoaded ? content.Catalog.Tables.Domains.UiScreens.CharSheet.Extra.QuestItemDesc : string.Empty;
        return desc.Length > 0 ? desc : $"{lines[qIdx].Label}\rA quest item.";
    }

    private string InspectInventorySlot(in InventoryItem item, int slotIdx)
    {
        var tables = content.IsLoaded ? content.Catalog.Tables : default;
        var built = magic.BuildItemDescription(slotIdx).TrimEnd('\r', '\n');

        if (built.Length == 0)
            built = ItemNamingRules.GetDisplayName(item, tables);

        var sb = new StringBuilder(built);

        if (item.IsUnidentified && item.DosCategory != InventoryItem.DosCategoryStack)
            sb.Append("\rStatus: Unidentified");
        else if (item.IsEnchanted && item.DosCategory != InventoryItem.DosCategoryStack)
            sb.Append("\rStatus: Identified Magic");

        var goldValue = ItemPricingRules.GetGoldValue(item, content.Catalog.Tables);

        if (goldValue > 0 && !item.IsUnidentified)
            sb.Append(CultureInfo.InvariantCulture, $"\rValue: {goldValue} gold");

        return sb.ToString();
    }

    private static string ReplaceFirst(string text, string token, string value)
    {
        var idx = text.IndexOf(token, StringComparison.Ordinal);
        return idx < 0 ? text : string.Concat(text.AsSpan(0, idx), value, text.AsSpan(idx + token.Length));
    }
}
