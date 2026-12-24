namespace ArenaRE;

/// <summary>Renders the character creation stat-allocation and portrait-selection paperdoll sheet stages.</summary>
[App]
public class AppCharCreationSheetRenderer(
    AppArenaContent content,
    AppPaperdollRenderer paperdoll,
    AppMenuHost host,
    AppCharCreationTextRenderer textRenderer)
{
    /// <summary>Renders the clean paperdoll sheet backdrop without modal dialogs or inline rename caret.</summary>
    public void RenderSheetBackdrop(in CharCreationRenderFrame frame) =>
        DrawSheetBase(frame.Draft, frame.Ui.SelectedAttr, false, 0, false);

    /// <summary>Renders the attribute rolling / bonus allocation sheet and any active modal dialog.</summary>
    public Box2i[] RenderStatAllocation(in CharCreationRenderFrame frame)
    {
        DrawSheetBase(
            frame.Draft,
            frame.Ui.SelectedAttr,
            frame.Edit.EditingSheetName,
            frame.Edit.NameCaretIndex,
            frame.Edit.CaretVisible);
        var cc = content.Catalog.Tables.Domains.UiScreens.CharCreation;

        switch (frame.Overlay)
        {
            case CharCreationOverlayKind.StatsFirstTimeNote:
                host.Ui.DrawMessageBox(
                    host.Screen, host.Ui.Marble2Tiles, host.Ui.ArenaFont, cc.FlowTexts.AttrNoteText, 0xFE, 5, true, true, 0, 0, 0, 200);
                return [];

            case CharCreationOverlayKind.StatsConfirmReroll:
                return textRenderer.DrawFormattedStackedMenu(
                    host.Ui.Marble2Tiles, host.Ui.FontA, cc.FlowTexts.RerollPrompt, cc.Menus.Reroll.Options, 0xFE, 5, 200);

            case CharCreationOverlayKind.StatsSpendPointsNotice:
                host.Ui.DrawMessageBox(
                    host.Screen,
                    host.Ui.Marble2Tiles,
                    host.Ui.ArenaFont,
                    cc.FlowTexts.SpendPointsNotice,
                    0xFD,
                    5,
                    true,
                    true,
                    0,
                    0,
                    0,
                    200);
                return [];

            default:
                return [];
        }
    }

    /// <summary>Renders the 10-face portrait selection sheet and any intro or final confirmation modal.</summary>
    public Box2i[] RenderPortraitSelect(in CharCreationRenderFrame frame)
    {
        DrawSheetBase(frame.Draft, frame.Ui.SelectedAttr, false, 0, false);
        var cc = content.Catalog.Tables.Domains.UiScreens.CharCreation;

        if (frame.Overlay == CharCreationOverlayKind.PortraitIntro)
        {
            host.Ui.DrawMessageBox(
                host.Screen, host.Ui.Marble2Tiles, host.Ui.ArenaFont, cc.FlowTexts.FaceIntroText, 0xFE, 5, true, true, 0, 0, 0, 200);
            return [];
        }

        if (frame.Overlay == CharCreationOverlayKind.PortraitConfirmFinal)
        {
            return textRenderer.DrawFormattedStackedMenu(
                host.Ui.Marble2Tiles, host.Ui.FontA, cc.GenderAndConfirm.ConfirmTitle, cc.Menus.Confirm.Options, 0xFE, 5, 200);
        }

        return [];
    }

    private void DrawSheetBase(
        CharacterCreationDraft draft,
        int selectedAttr,
        bool editingName,
        int nameCaretIndex,
        bool caretVisible)
    {
        var pal = host.Assets.TryGetPalette("CHARSHT.COL") ?? host.Assets.WorldPalette;

        if (pal != null)
            host.Screen.SetPalette(pal);

        host.Screen.Clear(0);

        var statName = content.Catalog.Tables.Domains.UiScreens.CharCreation.Assets.CharStatImageName;
        var statImg = host.Assets.TryGetImage(statName) ?? host.Assets.TryGetImage("CHARSTAT.IMG");

        if (statImg != null)
            host.Screen.DrawImage(statImg);

        var cls = content.Catalog.Characters.Classes[draft.Identity.ClassIndex];
        paperdoll.DrawPaperdollOverBackdrop(
            host.Screen,
            draft.Identity.RaceIndex,
            draft.Identity.IsFemale,
            cls.CanCastMagic,
            draft.Identity.FaceIndex,
            [],
            false,
            10,
            null);
        DrawCharStatText(draft, editingName, nameCaretIndex, caretVisible);

        var bonusName = content.Catalog.Tables.Domains.UiScreens.CharCreation.Assets.BonusImageName;
        var bonusImg = host.Assets.TryGetImage(bonusName) ?? host.Assets.TryGetImage("BONUS.IMG");

        if (bonusImg != null)
            host.Screen.DrawImage(bonusImg);

        if (host.Ui.ArenaFont != null)
            host.Screen.DrawText(host.Ui.ArenaFont, draft.BonusPoints.ToString(CultureInfo.InvariantCulture), new(92, 113), 0xFE);

        var upDown = host.Assets.TryGetImage("UPDOWN.IMG");

        if (upDown != null)
            host.Screen.DrawImageAt(upDown, new(38, 48 + Math.Clamp(selectedAttr, 0, 7) * 8), true);
    }

    private void DrawCharStatText(
        CharacterCreationDraft draft,
        bool editingName,
        int nameCaretIndex,
        bool caretVisible)
    {
        var font = host.Ui.ArenaFont;

        if (font == null)
            return;

        var cls = content.Catalog.Characters.Classes[draft.Identity.ClassIndex];
        var race = content.Catalog.Characters.Races[draft.Identity.RaceIndex];

        if (editingName)
            host.Screen.FillRect(new(new(11, 7), new(161, 16)), 0xFB);

        host.Screen.DrawText(font, draft.Identity.Name, new(11, 7), 0xFE);

        if (editingName && caretVisible)
        {
            var clampedCaret = Math.Clamp(nameCaretIndex, 0, draft.Identity.Name.Length);
            var caretX = 11 + font.MeasureText(draft.Identity.Name.AsSpan(0, clampedCaret));
            host.Screen.DrawText(font, "_", new(caretX, 7), 0xFF);
        }

        host.Screen.DrawText(font, race.Name, new(11, 16), 0xFE);
        host.Screen.DrawText(font, cls.Name, new(11, 25), 0xFE);
        DrawDerivedSheetStats(font, draft, cls);
    }

    private void DrawDerivedSheetStats(ArenaFont font, CharacterCreationDraft draft, ClassDef cls)
    {
        Span<byte> attrs256 = stackalloc byte[WorldPlayer.AttributeCount];

        for (var i = 0; i < WorldPlayer.AttributeCount; i++)
        {
            attrs256[i] = ArenaRng.AttrPercentTo256(draft.CurrentPercent[i]);
            host.Screen.DrawText(font, draft.CurrentPercent[i].ToString(CultureInfo.InvariantCulture), new(26, 52 + i * 8), 0xFE);
        }

        var derived = PlayerDerivedStats.Compute(attrs256);
        var (startSp, maxSp) = PlayerXpRules.ComputeStartingSpellPoints(
            cls, draft.CurrentPercent[(int)PlayerAttribute.Intelligence]);
        var maxHp = Math.Max(1, draft.RolledMaxHp);
        var maxFat = ArenaRng.Scale256ToPercentUnsigned(derived.Tiers.MaxFatigue >> 6);

        host.Screen.DrawText(font, CharCreationTextRules.FormatSigned(derived.Combat.DamageMod), new(86, 52), 0xFE);
        host.Screen.DrawText(font, derived.Vitals.MaxWeightKg.ToString(CultureInfo.InvariantCulture), new(145, 52), 0xFE);
        host.Screen.DrawText(font, $"{startSp}/{maxSp}", new(86, 60), 0xFE);
        host.Screen.DrawText(
            font, CharCreationTextRules.FormatSigned(-(ArenaRng.Scale256ToPercentSigned(derived.Vitals.MagicDef) / 5)), new(86, 68), 0xFE);
        host.Screen.DrawText(
            font, CharCreationTextRules.FormatSigned(ArenaRng.Scale256ToPercentSigned(derived.Combat.AttackMod) / 5), new(86, 76), 0xFE);
        host.Screen.DrawText(
            font, CharCreationTextRules.FormatSigned(ArenaRng.Scale256ToPercentSigned(derived.Combat.DefenceMod) / 5), new(145, 76), 0xFE);
        host.Screen.DrawText(font, CharCreationTextRules.FormatSigned(derived.Vitals.HpMod), new(86, 92), 0xFE);
        host.Screen.DrawText(font, CharCreationTextRules.FormatSigned(derived.Vitals.HealMod), new(145, 92), 0xFE);
        host.Screen.DrawText(
            font,
            CharCreationTextRules.FormatSigned(ArenaRng.Scale256ToPercentSigned(derived.Vitals.PersonalityMod) / 5),
            new(86, 100),
            0xFE);
        host.Screen.DrawText(font, $"{maxHp}/{maxHp}", new(45, 127), 0xFE);
        host.Screen.DrawText(font, $"{maxFat}/{maxFat}", new(45, 135), 0xFE);
        host.Screen.DrawText(font, draft.StartingGold.ToString(CultureInfo.InvariantCulture), new(45, 144), 0xFE);
        host.Screen.DrawText(font, "0", new(45, 158), 0xFE);
        host.Screen.DrawText(font, "1", new(45, 167), 0xFE);
    }
}
