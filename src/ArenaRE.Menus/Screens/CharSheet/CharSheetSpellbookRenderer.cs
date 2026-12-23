namespace ArenaRE;

/// <summary>Renders the full-screen <c>CHARSPEL.IMG</c> spellbook parchment viewer and delete confirmation modal.</summary>
public static class CharSheetSpellbookRenderer
{
    private static readonly string[] YesNoOptions = ["Yes", "No"];

    /// <summary>Draws <c>CHARSPEL.IMG</c>, spell info, optional rename/delete overlay, and cursor onto <paramref name="screen"/>.</summary>
    public static Box2i[] DrawSpellPagePixels(
        AppMenuHost host, WorldSession session, WorldSpellmaker spellmaker,
        ClassicFramebuffer screen, in CharSheetSpellbookState state, Vec2i cursorPos, bool drawCursor)
    {
        DrawSpellPageBackdrop(host, screen);
        var font = host.Ui.ArenaFont ?? host.Ui.TeenyFont;
        var spellOpt = ResolveDisplayedSpell(session, in state);

        if (font != null && spellOpt is { } spell)
            DrawSpellDetails(session, spellmaker, screen, font, in spell, state.Edit.IsRenaming ? state.Edit.NameEdit : null);

        var confirmRects = DrawDeleteConfirmMenu(host, screen, font, in state, cursorPos);

        if (drawCursor && !state.Edit.IsRenaming)
        {
            var effectiveCursor = !host.IsModernUiActive && confirmRects.Length >= 2
                ? ClassicUiBoxHelper.ClampOrWarpMenuCursor(
                    cursorPos, state.Edit.DeleteConfirmOpenedCursorPos, confirmRects[0], confirmRects[^1])
                : cursorPos;
            host.Ui.DrawCursor(screen, effectiveCursor);
        }

        return confirmRects;
    }

    private static void DrawSpellPageBackdrop(AppMenuHost host, ClassicFramebuffer screen)
    {
        var bg = host.Assets.TryGetImage("CHARSPEL.IMG") ?? host.Assets.TryGetImage("SPELLMKR.IMG");

        if (bg == null)
        {
            screen.Clear(0);
            return;
        }

        if (bg.Palette != null)
            screen.SetPalette(bg.Palette);

        screen.DrawImage(bg);
    }

    private static SpellDefinition? ResolveDisplayedSpell(WorldSession session, in CharSheetSpellbookState state)
    {
        if (state.Edit.StaleDisplayedSpell is { } stale)
            return stale;

        var list = session.Player.Pack.KnownSpellIds;
        return (uint)state.SpellIndex < (uint)list.Count
            ? session.State.Archive.TryGetSpell(list[state.SpellIndex])
            : null;
    }

    private static Box2i[] DrawDeleteConfirmMenu(
        AppMenuHost host, ClassicFramebuffer screen, ArenaFont? fallbackFont,
        in CharSheetSpellbookState state, Vec2i cursorPos)
    {
        if (string.IsNullOrEmpty(state.DeleteConfirmPrompt))
            return [];

        return host.Ui.DrawStackedMenu(
            screen,
            host.Ui.SpellPartsTiles ?? host.Ui.MarbleTiles,
            host.Ui.ArenaFont ?? fallbackFont,
            state.DeleteConfirmPrompt,
            YesNoOptions,
            cursorPos,
            CharSheetLayout.SpellPageConfirmTextColor,
            CharSheetLayout.SpellPageConfirmHighlightColor,
            5,
            ClassicFramebuffer.Height);
    }

    private static void DrawSpellDetails(
        WorldSession session, WorldSpellmaker spellmaker, ClassicFramebuffer screen,
        ArenaFont font, in SpellDefinition spell, ClassicLineEdit? activeNameEdit)
    {
        var draft = new SpellmakerDraft();
        draft.LoadFromSpellDefinition(spell);
        spellmaker.Forms.PopulateDraftMetadata(draft);

        var p = session.Player;
        var levelPlus1 = Math.Max(1, p.Identity.Level + 1);
        var wrappedPrice = (ushort)(spell.Cost + spell.Cost);
        var castingSpCost = (ushort)(spell.Cost / levelPlus1);
        var elemName = !spellmaker.Forms.UpdateElementRequirement(draft)
            ? ResolveElementName(spellmaker.Forms.GetElementOptions(draft), draft.Element)
            : "None";
        var tgtName = ResolveTargetName(spellmaker.Forms.GetTargetOptions(draft), draft.TargetType);

        screen.DrawText(font, p.Identity.Name, new(45, 23), CharSheetLayout.SpellPageTextColor);
        screen.DrawText(font, p.Status.Gold.ToString(CultureInfo.InvariantCulture), new(240, 23), CharSheetLayout.SpellPageTextColor);
        screen.DrawText(font, levelPlus1.ToString(CultureInfo.InvariantCulture), new(46, 33), CharSheetLayout.SpellPageTextColor);
        screen.DrawText(font, wrappedPrice.ToString(CultureInfo.InvariantCulture), new(250, 33), CharSheetLayout.SpellPageTextColor);

        if (activeNameEdit != null)
            DrawSpellNameEdit(screen, font, activeNameEdit);
        else screen.DrawText(font, spell.Name, new(69, 48), CharSheetLayout.SpellPageTextColor);

        screen.DrawText(font, elemName, new(244, 48), CharSheetLayout.SpellPageTextColor);
        screen.DrawText(font, tgtName, new(50, 59), CharSheetLayout.SpellPageTextColor);
        screen.DrawText(font, castingSpCost.ToString(CultureInfo.InvariantCulture), new(260, 59), CharSheetLayout.SpellPageTextColor);
        DrawSpellEffectSlots(spellmaker, screen, font, draft);
    }

    private static void DrawSpellEffectSlots(
        WorldSpellmaker spellmaker, ClassicFramebuffer screen, ArenaFont font, SpellmakerDraft draft)
    {
        var y = 82;

        for (var slot = 0; slot < SpellmakerDraft.MaxEffectSlots && y < 174; slot++)
        {
            if (draft.GetEffectId(slot) == SpellmakerDraft.EmptySlot)
                continue;

            var effTitle = spellmaker.Formatter.FormatEffectName(draft, slot);

            if (!string.IsNullOrEmpty(effTitle))
            {
                screen.DrawText(font, effTitle, new(18, y), CharSheetLayout.SpellPageTextColor);
                y += 10;
            }

            var descLines = spellmaker.Formatter.FormatEffectDescription(draft, slot);

            for (var i = 0; i < descLines.Count && y < 174; i++)
            {
                screen.DrawText(font, descLines[i], new(18, y), CharSheetLayout.SpellPageTextColor);
                y += 10;
            }
        }
    }

    private static void DrawSpellNameEdit(ClassicFramebuffer screen, ArenaFont font, ClassicLineEdit edit)
    {
        const int textX = 69;
        const int textY = 48;
        var text = edit.Text;

        if (text.Length > 0)
            screen.DrawText(font, text, new(textX, textY), CharSheetLayout.SpellPageTextColor);

        if (!edit.IsCursorVisible)
            return;

        var caretX = textX + edit.MeasurePrefixWidth(font, edit.CursorIndex);
        var chUnder = edit.CursorIndex < text.Length ? text[edit.CursorIndex] : ' ';
        var caretW = chUnder > ' ' ? Math.Max(2, font.GetGlyphWidth(chUnder)) : Math.Max(3, font.SpaceWidth);
        var caretH = Math.Max(1, font.Height - 1);
        var x0 = Math.Clamp(caretX, textX, ClassicFramebuffer.Width);
        var x1 = Math.Clamp(caretX + caretW, textX, ClassicFramebuffer.Width);
        var y0 = Math.Clamp(textY, 0, ClassicFramebuffer.Height);
        var y1 = Math.Clamp(textY + caretH, 0, ClassicFramebuffer.Height);
        var pixels = screen.Pixels;

        for (var py = y0; py < y1; py++)
        {
            var rowOff = py * ClassicFramebuffer.Width;

            for (var px = x0; px < x1; px++)
                pixels[rowOff + px] ^= CharSheetLayout.SpellPageTextColor;
        }
    }

    private static string ResolveElementName(
        IReadOnlyList<(SpellmakerElement Element, string Name)> opts,
        SpellmakerElement element)
    {
        for (var i = 0; i < opts.Count; i++)
        {
            if (opts[i].Element == element)
                return opts[i].Name;
        }

        return element.ToString();
    }

    private static string ResolveTargetName(
        IReadOnlyList<(SpellmakerTargetType TargetType, string Name)> opts,
        SpellmakerTargetType target)
    {
        for (var i = 0; i < opts.Count; i++)
        {
            if (opts[i].TargetType == target)
                return opts[i].Name;
        }

        return target.ToString();
    }
}
