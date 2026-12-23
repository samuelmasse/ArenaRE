namespace ArenaRE;

/// <summary>Renders Character Sheet Page 1: identity, inline rename, attributes, derived modifiers, vitals, and bonus arrows.</summary>
[Level]
public class LevelCharSheetPage1Renderer(
    AppArenaContent content,
    AppMenuHost host,
    WorldSession session)
{
    /// <summary>Draws the Page 1 stat panel and all dynamic text overlays onto <see cref="AppMenuHost.Screen"/>.</summary>
    public void Draw(in CharSheetRenderContext ctx)
    {
        var screen = host.Screen;
        var showLevelUp = ctx.Bonus.InLevelUpMode || ctx.Bonus.BonusPoints > 0;
        var statImg = host.Assets.TryGetImage("CHARSTAT.IMG");

        if (statImg != null)
        {
            screen.DrawImage(statImg);

            if (!showLevelUp)
                session.State.Carryover.Render.CaptureScratchArmorWindow(
                    statImg.Pixels, WorldRenderCarryover.ScratchArmorBaseOffset);
        }

        if (!showLevelUp)
        {
            var page2Img = host.Assets.TryGetImage("PAGE2.IMG");

            if (page2Img != null)
                screen.DrawImage(page2Img);
        }

        var font = host.Ui.ArenaFont;

        if (font == null)
            return;

        DrawIdentity(screen, font, ctx.NameEdit);
        DrawAttributes(screen, font, showLevelUp);
        DrawModifiers(screen, font);
        DrawVitalsAndProgress(screen, font, showLevelUp);

        if (showLevelUp)
            DrawLevelUpControls(screen, font, ctx.Bonus);
    }

    /// <summary>Draws only Page 1 dynamic text and bonus-point counter without backdrop artwork or arrow sprites.</summary>
    public void DrawTextOnly(in CharSheetRenderContext ctx)
    {
        var font = host.Ui.ArenaFont;

        if (font == null)
            return;

        var screen = host.Screen;
        DrawIdentity(screen, font, ctx.NameEdit);
        DrawAttributes(screen, font, true);
        DrawModifiers(screen, font);
        DrawVitalsAndProgress(screen, font, true);
        screen.DrawText(font, ctx.Bonus.BonusPoints.ToString(CultureInfo.InvariantCulture), new(92, 113), CharSheetLayout.SheetTextBright);
    }

    private void DrawIdentity(ClassicFramebuffer screen, ArenaFont font, in CharSheetNameEditView nameEdit)
    {
        var p = session.Player;
        var cls = content.Catalog.Characters.Classes[p.Identity.ClassIndex];
        var race = content.Catalog.Characters.Races[p.Identity.RaceIndex];

        if (nameEdit.IsEditing)
        {
            var draft = nameEdit.DraftName ?? string.Empty;
            screen.FillRect(CharSheetLayout.NameEditRect, CharSheetLayout.NameEditBgColor);
            screen.DrawText(font, draft, new(11, 7), CharSheetLayout.SheetTextBright);

            if (nameEdit.CursorBlinkOn)
            {
                var caretIdx = Math.Clamp(nameEdit.CaretPos, 0, draft.Length);
                var caretX = 11 + font.MeasureText(draft.AsSpan(0, caretIdx));
                var maxX = Math.Min(CharSheetLayout.NameEditRect.Max.X - 1, caretX + 2);
                screen.FillRect(new(new(caretX, 7), new(maxX, 15)), CharSheetLayout.SheetTextBright);
            }
        }
        else screen.DrawText(font, p.Identity.Name, new(11, 7), CharSheetLayout.SheetTextBright);

        screen.DrawText(font, race.Name, new(11, 16), CharSheetLayout.SheetTextBright);
        screen.DrawText(font, cls.Name, new(11, 25), CharSheetLayout.SheetTextBright);
    }

    private void DrawAttributes(ClassicFramebuffer screen, ArenaFont font, bool showLevelUp)
    {
        var p = session.Player;
        var buffGreen = screen.FindNearestColor(64, 232, 64);
        var drainRed = screen.FindNearestColor(232, 56, 56);

        for (var i = 0; i < WorldPlayer.AttributeCount; i++)
        {
            var cur256 = p.Attributes.Attrs256[i];
            var base256 = p.Attributes.BaseAttrs256[i];
            var attrColor = showLevelUp
                ? CharSheetLayout.SheetTextBright
                : cur256 > base256
                    ? buffGreen
                    : cur256 < base256
                        ? drainRed
                        : CharSheetLayout.SheetTextBright;
            var pct = ArenaRng.Attr256ToPercent(cur256);
            screen.DrawText(font, pct.ToString(CultureInfo.InvariantCulture), new(26, 52 + i * 8), attrColor);
        }
    }

    private void DrawModifiers(ClassicFramebuffer screen, ArenaFont font)
    {
        var p = session.Player;
        var maxWeightKg = ArenaRng.Scale256ToPercentUnsigned(p.Vitals.Derived.Vitals.MaxWeight);
        var magicDefDisp = -(ArenaRng.Scale256ToPercentSigned(p.Vitals.Derived.Vitals.MagicDef) / 5);
        var attackModDisp = ArenaRng.Scale256ToPercentSigned(p.Vitals.Derived.Combat.AttackMod) / 5;
        var defenceModDisp = ArenaRng.Scale256ToPercentSigned(p.Vitals.Derived.Combat.DefenceMod) / 5;
        var personalityModDisp = ArenaRng.Scale256ToPercentSigned(p.Vitals.Derived.Vitals.PersonalityMod) / 5;

        screen.DrawText(font, FormatSigned(p.Vitals.Derived.Combat.DamageMod), new(86, 52), CharSheetLayout.SheetTextBright);
        screen.DrawText(font, maxWeightKg.ToString(CultureInfo.InvariantCulture), new(145, 52), CharSheetLayout.SheetTextBright);
        screen.DrawText(font, $"{p.Vitals.Sp}/{p.Vitals.MaxSp}", new(86, 60), CharSheetLayout.SheetTextBright);
        screen.DrawText(font, FormatSigned(magicDefDisp), new(86, 68), CharSheetLayout.SheetTextBright);
        screen.DrawText(font, FormatSigned(attackModDisp), new(86, 76), CharSheetLayout.SheetTextBright);
        screen.DrawText(font, FormatSigned(defenceModDisp), new(145, 76), CharSheetLayout.SheetTextBright);
        screen.DrawText(font, FormatSigned(p.Vitals.Derived.Vitals.HpMod), new(86, 92), CharSheetLayout.SheetTextBright);
        screen.DrawText(font, FormatSigned(p.Vitals.Derived.Vitals.HealMod), new(145, 92), CharSheetLayout.SheetTextBright);
        screen.DrawText(font, FormatSigned(personalityModDisp), new(86, 100), CharSheetLayout.SheetTextBright);
    }

    private void DrawVitalsAndProgress(ClassicFramebuffer screen, ArenaFont font, bool showLevelUp)
    {
        var p = session.Player;
        var displayHp = showLevelUp ? p.Vitals.MaxHp : p.Vitals.Hp;
        screen.DrawText(font, $"{displayHp}/{p.Vitals.MaxHp}", new(45, 127), CharSheetLayout.SheetTextBright);
        var curFat = ArenaRng.Scale256ToPercentUnsigned(p.Vitals.Fatigue >> 6);
        var maxFat = ArenaRng.Scale256ToPercentUnsigned(p.Attributes.Attrs256[0] + p.Attributes.Attrs256[5]);
        screen.DrawText(font, $"{curFat}/{maxFat}", new(45, 135), CharSheetLayout.SheetTextBright);
        screen.DrawText(font, p.Status.Gold.ToString(CultureInfo.InvariantCulture), new(45, 144), CharSheetLayout.SheetTextBright);
        screen.DrawText(font, p.Status.Xp.ToString(CultureInfo.InvariantCulture), new(45, 158), CharSheetLayout.SheetTextBright);
        screen.DrawText(font, (p.Identity.Level + 1).ToString(CultureInfo.InvariantCulture), new(45, 167), CharSheetLayout.SheetTextBright);
    }

    private void DrawLevelUpControls(ClassicFramebuffer screen, ArenaFont font, in CharSheetBonusView bonus)
    {
        var bonusImg = host.Assets.TryGetImage("BONUS.IMG");

        if (bonusImg != null)
            screen.DrawImage(bonusImg);

        screen.DrawText(font, bonus.BonusPoints.ToString(CultureInfo.InvariantCulture), new(92, 113), CharSheetLayout.SheetTextBright);
        var upDown = host.Assets.TryGetImage("UPDOWN.IMG");

        if (upDown != null)
            screen.DrawImageAt(upDown, new(38, 48 + Math.Clamp(bonus.SelectedAttr, 0, 7) * 8), true);
    }

    private static string FormatSigned(int val) =>
        val >= 0 ? $"+{val.ToString(CultureInfo.InvariantCulture)}" : val.ToString(CultureInfo.InvariantCulture);
}
