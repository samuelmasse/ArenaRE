namespace ArenaRE;

/// <summary>Renders interactive numeric prompt, Yes/No confirmation, strip message, and button modals over shop screens.</summary>
[Level]
public class LevelShopModalRenderer(AppMenuHost menuHost)
{
    /// <summary>Default left X pixel coordinate for <c>MENUSCRN.IMG</c> strip messages.</summary>
    public const int DefaultStripTextX = 35;

    /// <summary>Left X pixel coordinate for <c>MENUSCRN.IMG</c> dialog strip messages.</summary>
    public const int DialogStripTextX = 32;

    /// <summary>Renders either the classic inline <c>MENUSCRN.IMG</c> prompt or a centered numeric entry box.</summary>
    public void DrawNumericInputModal(in ShopNumericInputView num, Vec2i cursorPos, ref ShopModalHits hits)
    {
        if (num.IsDosMenuScrnPrompt)
        {
            DrawMenuScrnNumericPrompt(in num);
            return;
        }

        const int boxX = 48;
        const int boxY = 30;
        const int boxW = 224;
        const int boxH = 82;
        var framebuffer = menuHost.Screen;
        var ui = menuHost.Ui;
        ui.DrawNineSliceBox(framebuffer, ui.ParchTiles ?? ui.MarbleTiles, boxX, boxY, boxW, boxH);

        var headFont = ui.FontA ?? ui.ArenaFont;
        var bodyFont = ui.TeenyFont ?? ui.ArenaFont;

        if (headFont != null)
            framebuffer.DrawTextCentered(headFont, num.Title, 160, boxY + 8, 0xFC);

        if (bodyFont != null)
            DrawNumericInputBody(framebuffer, bodyFont, in num, boxY, boxW);

        hits.InputConfirmRect = new(new(boxX + 22, boxY + boxH - 18), new(boxX + 106, boxY + boxH - 6));
        hits.InputCancelRect = new(new(boxX + 118, boxY + boxH - 18), new(boxX + 202, boxY + boxH - 6));
        DrawButton(hits.InputConfirmRect, "OK [Enter]", cursorPos, 0x48);
        DrawButton(hits.InputCancelRect, "Cancel [Esc]", cursorPos, 0xE8);
    }

    /// <summary>Renders either the classic <c>MENUSCRN.IMG</c> <c>YESNO.IMG</c> strip or a centered confirmation box.</summary>
    public void DrawYesNoModal(in ShopYesNoView yn, Vec2i cursorPos, ref ShopModalHits hits)
    {
        if (yn.IsMenuScrnStrip)
        {
            DrawMenuScrnYesNoStrip(in yn, ref hits);
            return;
        }

        if (yn.IsStackedPrompt)
        {
            DrawStackedQuestYesNo(in yn, cursorPos, ref hits);
            return;
        }

        const int boxX = 30;
        const int boxY = 24;
        const int boxW = 260;
        const int boxH = 94;
        var framebuffer = menuHost.Screen;
        var ui = menuHost.Ui;
        ui.DrawNineSliceBox(framebuffer, ui.ParchTiles ?? ui.MarbleTiles, boxX, boxY, boxW, boxH);

        var headFont = ui.FontA ?? ui.ArenaFont;
        var bodyFont = ui.TeenyFont ?? ui.ArenaFont;

        if (headFont != null && !string.IsNullOrWhiteSpace(yn.Title))
            framebuffer.DrawTextCentered(headFont, yn.Title, 160, boxY + 7, 0xFC);

        if (bodyFont != null && !string.IsNullOrWhiteSpace(yn.Body))
        {
            var lines = ClassicFramebuffer.WrapText(bodyFont, yn.Body, boxW - 24);

            for (var i = 0; i < Math.Min(6, lines.Count); i++)
                framebuffer.DrawText(bodyFont, lines[i], new(boxX + 12, boxY + 21 + i * 9), 0xC0);
        }

        DrawYesNoButtons(in yn, cursorPos, boxX, boxY + boxH - 20, boxY + boxH - 7, ref hits);
    }

    /// <summary>Renders a click-to-dismiss message inside the bottom <c>MENUSCRN.IMG</c> strip.</summary>
    public void DrawStripMessage(string text, int textX)
    {
        var dosFont = menuHost.Ui.TeenyFont ?? menuHost.Ui.ArenaFont;

        if (dosFont == null || string.IsNullOrEmpty(text))
            return;

        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');
        var count = Math.Min(HaggleRules.DialogLinesPerPage, lines.Length);

        for (var i = 0; i < count; i++)
            menuHost.Screen.DrawText(dosFont, lines[i], new(textX, 145 + i * 9), 0xC0);
    }

    /// <summary>Draws a simple bordered button with hover highlighting.</summary>
    public void DrawButton(Box2i rect, string label, Vec2i cursorPos, byte baseColor)
    {
        var framebuffer = menuHost.Screen;
        var ui = menuHost.Ui;
        var hovered = AppMenuHost.ContainsInclusive(rect, cursorPos);
        var color = hovered ? AppUiToolkit.GetHoverColor(baseColor) : baseColor;
        framebuffer.DrawBox(rect, hovered ? (byte)0x18 : (byte)0x08, color);
        var font = ui.TeenyFont ?? ui.ArenaFont;

        if (font != null)
            framebuffer.DrawTextCentered(font, label, rect.Min.X + (rect.Size.X >> 1), rect.Min.Y + 3, color);
    }

    private void DrawMenuScrnYesNoStrip(in ShopYesNoView yn, ref ShopModalHits hits)
    {
        var framebuffer = menuHost.Screen;
        var btnPic = menuHost.Assets.TryGetImage(yn.StripButtonsImage ?? "YESNO.IMG");

        if (btnPic != null)
            framebuffer.DrawImageAt(btnPic, new(89, 127), true);

        hits.YesRect = new(new(89, 127), new(135, 139));
        hits.NoRect = new(new(136, 127), new(180, 139));
        hits.ThirdRect = new(new(181, 127), new(225, 139));
        var dosFont = menuHost.Ui.TeenyFont ?? menuHost.Ui.ArenaFont;

        if (dosFont == null || string.IsNullOrEmpty(yn.Body))
            return;

        var lines = yn.Body.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');
        var count = Math.Min(HaggleRules.DialogLinesPerPage, lines.Length);

        for (var i = 0; i < count; i++)
            framebuffer.DrawText(dosFont, lines[i], new(32, 145 + i * 9), 0xC0);
    }

    private void DrawStackedQuestYesNo(in ShopYesNoView yn, Vec2i cursorPos, ref ShopModalHits hits)
    {
        var ui = menuHost.Ui;
        var rects = ui.DrawStackedMenu(
            menuHost.Screen,
            ui.MarbleTiles,
            ui.ArenaFont,
            yn.Body,
            [yn.YesLabel, yn.NoLabel],
            cursorPos,
            QuestRules.DefaultQuestTextColor,
            0xC0,
            5,
            ClassicFramebuffer.Height,
            leftAlignTitle: yn.LeftAlignStackedTitle);
        hits.YesRect = rects.Length > 0 ? rects[0] : default;
        hits.NoRect = rects.Length > 1 ? rects[1] : default;
        hits.ThirdRect = default;
    }

    private void DrawMenuScrnNumericPrompt(in ShopNumericInputView num)
    {
        var dosFont = menuHost.Ui.TeenyFont ?? menuHost.Ui.ArenaFont;

        if (dosFont == null)
            return;

        var lines = num.Prompt.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');
        var count = Math.Min(HaggleRules.DialogLinesPerPage, lines.Length);

        for (var i = 0; i < count; i++)
            menuHost.Screen.DrawText(dosFont, lines[i], new(32, 145 + i * 9), 0xC0);

        if (!string.IsNullOrEmpty(num.InputText))
            menuHost.Screen.DrawText(dosFont, num.InputText, new(34, 147 + count * 8), 0xC0);
    }

    private static void DrawNumericInputBody(
        ClassicFramebuffer framebuffer,
        ArenaFont bodyFont,
        in ShopNumericInputView num,
        int boxY,
        int boxW)
    {
        var lines = ClassicFramebuffer.WrapText(bodyFont, num.Prompt, boxW - 24);

        for (var i = 0; i < Math.Min(2, lines.Count); i++)
            framebuffer.DrawTextCentered(bodyFont, lines[i], 160, boxY + 23 + i * 9, 0xC0);

        var field = new Box2i(new(112, boxY + 42), new(208, boxY + 55));
        framebuffer.DrawBox(field, 0x00, 0xFC);
        framebuffer.DrawText(bodyFont, num.InputText + "_", new(field.Min.X + 6, field.Min.Y + 3), 0xFF);

        if (!string.IsNullOrWhiteSpace(num.Hint))
            framebuffer.DrawTextCentered(bodyFont, num.Hint, 160, boxY + 57, 0xFE);
    }

    private void DrawYesNoButtons(
        in ShopYesNoView yn,
        Vec2i cursorPos,
        int boxX,
        int btnY0,
        int btnY1,
        ref ShopModalHits hits)
    {
        if (!string.IsNullOrWhiteSpace(yn.ThirdLabel))
        {
            hits.YesRect = new(new(boxX + 14, btnY0), new(boxX + 88, btnY1));
            hits.NoRect = new(new(boxX + 94, btnY0), new(boxX + 168, btnY1));
            hits.ThirdRect = new(new(boxX + 174, btnY0), new(boxX + 246, btnY1));
            DrawButton(hits.YesRect, yn.YesLabel, cursorPos, 0x48);
            DrawButton(hits.NoRect, yn.NoLabel, cursorPos, 0xFE);
            DrawButton(hits.ThirdRect, yn.ThirdLabel, cursorPos, 0xE8);
            return;
        }

        hits.YesRect = new(new(boxX + 36, btnY0), new(boxX + 126, btnY1));
        hits.NoRect = new(new(boxX + 134, btnY0), new(boxX + 224, btnY1));
        DrawButton(hits.YesRect, yn.YesLabel, cursorPos, 0x48);
        DrawButton(hits.NoRect, yn.NoLabel, cursorPos, 0xE8);
    }
}
