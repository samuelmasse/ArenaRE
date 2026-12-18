namespace ArenaRE;

/// <summary>Renders Character Sheet Page 2: equipment list, quest rows, spellbook list, and lower-left info panel.</summary>
[Level]
public class LevelCharSheetPage2Renderer(
    AppArenaContent content,
    AppMenuHost host,
    WorldSession session,
    LevelMagicSystem magic)
{
    /// <summary>Draws the Page 2 backdrop, header, scrollable list, and lower-left info panel.</summary>
    public void Draw(in CharSheetRenderContext ctx)
    {
        var screen = host.Screen;
        var equipImg = host.Assets.TryGetImage("EQUIP.IMG");

        if (equipImg != null)
            screen.DrawImage(equipImg);

        if (ctx.Page.ShowSpells)
        {
            var spellBk = host.Assets.TryGetImage("SPELLBK.IMG");

            if (spellBk != null)
                screen.DrawImage(spellBk);

            var equipB = host.Assets.TryGetImage("EQUIPB.IMG");

            if (equipB != null)
                screen.DrawImage(equipB);
        }

        var font = host.Ui.ArenaFont;
        var listFont = host.Ui.TeenyFont;

        if (font == null || listFont == null)
            return;

        DrawHeader(screen, font);

        if (ctx.Page.ShowSpells)
            DrawSpellRows(screen, listFont, font, in ctx);
        else DrawItemAndQuestRows(screen, listFont, font, in ctx);
    }

    private void DrawHeader(ClassicFramebuffer screen, ArenaFont font)
    {
        var p = session.Player;
        var cls = content.Catalog.Characters.Classes[p.Identity.ClassIndex];
        var race = content.Catalog.Characters.Races[p.Identity.RaceIndex];
        screen.DrawText(font, p.Identity.Name, new(11, 7), CharSheetLayout.SheetTextBright);
        screen.DrawText(font, race.Name, new(11, 16), CharSheetLayout.SheetTextBright);
        screen.DrawText(font, cls.Name, new(11, 25), CharSheetLayout.SheetTextBright);
        screen.DrawText(font, (p.Identity.Level + 1).ToString(CultureInfo.InvariantCulture), new(128, 23), CharSheetLayout.SheetTextBright);
    }

    private void DrawItemAndQuestRows(ClassicFramebuffer screen, ArenaFont listFont, ArenaFont infoFont, in CharSheetRenderContext ctx)
    {
        var inv = session.Player.Pack.Inventory;
        var cls = content.Catalog.Characters.Classes[session.Player.Identity.ClassIndex];
        var tables = content.IsLoaded ? content.Catalog.Tables : (ExeGameTables?)null;
        var rowIdx = 0;

        for (var i = 0; i < inv.Length; i++)
        {
            if (!inv[i].IsOccupied)
                continue;

            var vis = rowIdx - ctx.Page.Scroll;

            if (vis is >= 0 and < CharSheetLayout.VisibleListRows)
            {
                var y = 50 + vis * 11;
                var item = inv[i];
                var color = ResolveInventoryRowColor(in item, cls);
                var label = FormatInventoryRowLabel(in item, tables);

                if (rowIdx == ctx.Page.SelectedRow)
                    screen.DrawRect(new(new(12, y - 2), new(158, y + 10)), CharSheetLayout.SheetTextAlert);

                screen.DrawText(listFont, label, new(14, y), color);
            }

            rowIdx++;
        }

        DrawQuestRows(screen, listFont, ctx.Overlays.QuestLines, ctx.Page.Scroll, ctx.Page.SelectedRow, rowIdx);

        if (ctx.Overlays.PanelLines is { Count: > 0 })
            DrawEquipPanelLines(screen, infoFont, listFont, ctx.Overlays);
    }

    private static void DrawQuestRows(
        ClassicFramebuffer screen,
        ArenaFont listFont,
        IReadOnlyList<CharSheetQuestLine>? questLines,
        int scroll,
        int selectedRow,
        int rowIdx)
    {
        if (questLines == null)
            return;

        for (var q = 0; q < questLines.Count; q++)
        {
            var vis = rowIdx - scroll;

            if (vis is >= 0 and < CharSheetLayout.VisibleListRows)
            {
                var y = 50 + vis * 11;

                if (rowIdx == selectedRow)
                    screen.DrawRect(new(new(12, y - 2), new(158, y + 10)), CharSheetLayout.SheetTextAlert);

                screen.DrawText(listFont, questLines[q].Label, new(14, y), CharSheetLayout.SheetTextAlert);
            }

            rowIdx++;
        }
    }

    private void DrawSpellRows(ClassicFramebuffer screen, ArenaFont listFont, ArenaFont infoFont, in CharSheetRenderContext ctx)
    {
        var list = session.Player.Pack.KnownSpellIds;
        SpellDefinition? selectedSpell = null;

        for (var r = 0; r < CharSheetLayout.VisibleListRows && ctx.Page.Scroll + r < list.Count; r++)
        {
            var idx = ctx.Page.Scroll + r;
            var spell = session.State.Archive.TryGetSpell(list[idx]);

            if (spell == null)
                continue;

            var y = 50 + r * 11;

            if (idx == ctx.Page.SelectedRow)
            {
                screen.DrawRect(new(new(12, y - 2), new(158, y + 10)), CharSheetLayout.SheetTextAlert);
                selectedSpell = spell.Value;
            }

            screen.DrawText(listFont, spell.Value.Name, new(14, y), CharSheetLayout.SpellListColor);
        }

        if (ctx.Overlays.PanelLines is { Count: > 0 })
        {
            DrawEquipPanelLines(screen, infoFont, listFont, ctx.Overlays);
            return;
        }

        if (selectedSpell != null)
        {
            var sp = selectedSpell.Value;
            screen.DrawTextCentered(infoFont, sp.Name, 85, 150, CharSheetLayout.ItemEquippedColor);
            screen.DrawTextCentered(infoFont, $"Cost: {magic.GetCastingCost(sp)} SP", 85, 163, CharSheetLayout.SheetTextBright);
        }
    }

    private static void DrawEquipPanelLines(
        ClassicFramebuffer screen,
        ArenaFont infoFont,
        ArenaFont listFont,
        in CharSheetOverlayView overlays)
    {
        var lines = overlays.PanelLines!;
        var count = Math.Min(lines.Count, 4);
        var startY = count >= 4 ? 144 : count == 1 ? 160 : 149;
        var step = count >= 4 ? 10 : 11;

        for (var i = 0; i < count; i++)
        {
            var text = lines[i];
            var font = infoFont.MeasureText(text) <= 156 ? infoFont : listFont;
            var color = i == 0 ? overlays.PanelFirstLineColor : overlays.PanelBodyColor;
            screen.DrawTextCentered(font, text, 85, startY + i * step, color);
        }
    }

    private static byte ResolveInventoryRowColor(in InventoryItem item, ClassDef cls)
    {
        if (item.IsEnchanted && item.IsUnidentified)
            return item.IsEquipped ? CharSheetLayout.ItemEnchantedEquippedColor : CharSheetLayout.ItemEnchantedColor;

        if (!ItemQueryRules.CanClassEquip(item, cls, out _))
            return CharSheetLayout.SheetTextAlert;

        return item.IsEquipped ? CharSheetLayout.ItemEquippedColor : CharSheetLayout.ItemUsableColor;
    }

    private static string FormatInventoryRowLabel(in InventoryItem item, ExeGameTables? tables)
    {
        var name = ItemNamingRules.GetDisplayName(item, tables ?? default);

        if (item.DosCategory != InventoryItem.DosCategoryStack || item.IsUnidentified)
            return name;

        if (tables is { } t)
        {
            var fmt = t.Domains.UiScreens.CharSheet.Extra.StackCountFormat;

            if (fmt.Length > 0)
            {
                var replaced = ReplaceFirst(fmt, "%s", name);
                return ReplaceFirst(replaced, "%d", item.StackCount.ToString(CultureInfo.InvariantCulture));
            }
        }

        return $"{name} ({item.StackCount})";
    }

    private static string ReplaceFirst(string text, string token, string value)
    {
        var idx = text.IndexOf(token, StringComparison.Ordinal);
        return idx < 0 ? text : string.Concat(text.AsSpan(0, idx), value, text.AsSpan(idx + token.Length));
    }
}
