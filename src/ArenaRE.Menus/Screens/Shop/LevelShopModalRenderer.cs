namespace ArenaRE;

/// <summary>Renders interactive haggle, numeric prompt, and Yes/No confirmation modals over shop screens.</summary>
[Level]
public class LevelShopModalRenderer(AppMenuHost menuHost)
{
    private const string MorePromptText = "...More";
    private const byte MorePromptColor = 0x4B;
    private const int MorePromptX = 285;
    private const int MorePromptY = 169;

    /// <summary>Renders either the classic <c>MENUSCRN.IMG</c> haggle strip or the repair/identify negotiation panel.</summary>
    public void DrawHaggleModal(in ShopHaggleView haggle, Vec2i cursorPos, ref ShopHaggleHits hits)
    {
        if (HaggleRules.IsStandardDosHaggleMode(haggle.Header.Mode))
        {
            DrawStandardHaggleStrip(in haggle, ref hits);
            return;
        }

        DrawPanelHaggleModal(in haggle, cursorPos, ref hits);
    }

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

    /// <summary>Default left X pixel coordinate for <c>MENUSCRN.IMG</c> strip messages.</summary>
    public const int DefaultStripTextX = 35;

    /// <summary>Left X pixel coordinate for <c>MENUSCRN.IMG</c> dialog strip messages.</summary>
    public const int DialogStripTextX = 32;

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

    private void DrawStandardHaggleStrip(in ShopHaggleView haggle, ref ShopHaggleHits hits)
    {
        var framebuffer = menuHost.Screen;
        var isInformant = HaggleRules.IsInformantMode(haggle.Header.Mode);
        var isShopConfirm = !isInformant && haggle.Phase == ShopHagglePhase.Confirm;
        var isFixedPriceMenu = haggle.Phase == ShopHagglePhase.Menu && !haggle.CanCounterOffer;
        var useYesNo = isShopConfirm || isFixedPriceMenu;
        var btnPic = menuHost.Assets.TryGetImage(useYesNo ? "YESNO.IMG" : "NEGOTBUT.IMG");

        if (btnPic != null)
            framebuffer.DrawImageAt(btnPic, new(89, 127), true);

        hits.AcceptRect = new(new(89, 127), new(135, 139));
        hits.SubmitRect = new(new(136, 127), new(180, 139));
        hits.WalkAwayRect = new(new(181, 127), new(225, 139));

        var dosFont = menuHost.Ui.TeenyFont ?? menuHost.Ui.ArenaFont;

        if (dosFont == null)
            return;

        if (haggle.Phase == ShopHagglePhase.EnterOffer)
        {
            var prompt = string.IsNullOrEmpty(haggle.PromptLabel)
                ? "Enter counter offer :               "
                : haggle.PromptLabel;
            framebuffer.DrawText(dosFont, prompt, new(32, 145), 0xC0);

            if (!string.IsNullOrEmpty(haggle.OfferInput))
                framebuffer.DrawText(dosFont, haggle.OfferInput, new(34, 155), 0xC0);

            return;
        }

        if (!string.IsNullOrEmpty(haggle.Dialogue))
        {
            var lines = haggle.Dialogue.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');
            var count = Math.Min(HaggleRules.DialogLinesPerPage, lines.Length);

            for (var i = 0; i < count; i++)
                framebuffer.DrawText(dosFont, lines[i], new(32, 145 + i * 9), 0xC0);

            if (lines.Length > HaggleRules.DialogLinesPerPage)
                framebuffer.DrawText(dosFont, MorePromptText, new(MorePromptX, MorePromptY), MorePromptColor);
        }
    }

    private void DrawPanelHaggleModal(in ShopHaggleView haggle, Vec2i cursorPos, ref ShopHaggleHits hits)
    {
        const int boxX = 24;
        const int boxY = 22;
        const int boxW = 272;
        const int boxH = 100;
        var framebuffer = menuHost.Screen;
        var ui = menuHost.Ui;
        ui.DrawNineSliceBox(framebuffer, ui.ParchTiles ?? ui.MarbleTiles, boxX, boxY, boxW, boxH);

        var headFont = ui.FontA ?? ui.ArenaFont;
        var bodyFont = ui.TeenyFont ?? ui.ArenaFont;

        if (headFont != null)
        {
            var heading = string.IsNullOrWhiteSpace(haggle.Header.Title) ? "NEGOTIATION" : haggle.Header.Title;
            framebuffer.DrawTextCentered(headFont, heading, 160, boxY + 6, 0xFC);
        }

        if (bodyFont != null)
            DrawPanelHaggleBody(framebuffer, bodyFont, in haggle, boxX, boxY, boxW);

        DrawPanelHaggleButtons(in haggle, cursorPos, boxX, boxY + boxH - 22, boxY + boxH - 8, ref hits);
    }

    private static void DrawPanelHaggleBody(
        ClassicFramebuffer framebuffer,
        ArenaFont bodyFont,
        in ShopHaggleView haggle,
        int boxX,
        int boxY,
        int boxW)
    {
        var priceLine = haggle.Header.Mode switch
        {
            HaggleMode.Sell => $"Merchant Offer: {haggle.Header.CurrentPrice} gold",
            HaggleMode.Repair => $"Terms: {haggle.Header.CurrentPrice} gold / {haggle.Header.RepairDays} day(s)",
            HaggleMode.Identify => $"Identify Fee: {haggle.Header.CurrentPrice} gold",
            _ => $"Asking Price: {haggle.Header.CurrentPrice} gold",
        };
        framebuffer.DrawText(bodyFont, priceLine, new(boxX + 12, boxY + 20), 0xFE);

        if (!string.IsNullOrWhiteSpace(haggle.Dialogue))
        {
            var lines = ClassicFramebuffer.WrapText(bodyFont, haggle.Dialogue, boxW - 24);

            for (var i = 0; i < Math.Min(3, lines.Count); i++)
                framebuffer.DrawText(bodyFont, lines[i], new(boxX + 12, boxY + 32 + i * 9), 0xC0);
        }

        if (!haggle.CanCounterOffer)
            return;

        var prompt = string.IsNullOrWhiteSpace(haggle.PromptLabel)
            ? (haggle.IsRepairDaysInput ? "Desired Days:" : "Your Offer:")
            : haggle.PromptLabel;
        framebuffer.DrawText(bodyFont, prompt, new(boxX + 12, boxY + 62), 0xFE);

        var inputBox = new Box2i(new(boxX + 126, boxY + 59), new(boxX + 206, boxY + 72));
        framebuffer.DrawBox(inputBox, 0x00, 0xFC);
        framebuffer.DrawText(bodyFont, haggle.OfferInput + "_", new(inputBox.Min.X + 4, inputBox.Min.Y + 3), 0xFF);
    }

    private void DrawPanelHaggleButtons(
        in ShopHaggleView haggle,
        Vec2i cursorPos,
        int boxX,
        int btnY0,
        int btnY1,
        ref ShopHaggleHits hits)
    {
        if (haggle.Header.Mode == HaggleMode.Repair)
        {
            hits.SubmitRect = new(new(boxX + 8, btnY0), new(boxX + 74, btnY1));
            hits.AltRect = new(new(boxX + 78, btnY0), new(boxX + 144, btnY1));
            hits.AcceptRect = new(new(boxX + 148, btnY0), new(boxX + 208, btnY1));
            hits.WalkAwayRect = new(new(boxX + 212, btnY0), new(boxX + 264, btnY1));
            DrawButton(hits.SubmitRect, "Offer", cursorPos, 0xFE);
            DrawButton(hits.AltRect, haggle.IsRepairDaysInput ? "Edit Gold" : "Edit Days", cursorPos, 0xFC);
            DrawButton(hits.AcceptRect, "Accept", cursorPos, 0x48);
            DrawButton(hits.WalkAwayRect, "Leave", cursorPos, 0xE8);
            return;
        }

        if (haggle.CanCounterOffer)
        {
            hits.SubmitRect = new(new(boxX + 10, btnY0), new(boxX + 94, btnY1));
            hits.AcceptRect = new(new(boxX + 98, btnY0), new(boxX + 186, btnY1));
            hits.WalkAwayRect = new(new(boxX + 190, btnY0), new(boxX + 262, btnY1));
            DrawButton(hits.SubmitRect, "Offer [Ent]", cursorPos, 0xFE);
            DrawButton(hits.AcceptRect, "Accept [A]", cursorPos, 0x48);
            DrawButton(hits.WalkAwayRect, "Leave [Esc]", cursorPos, 0xE8);
            return;
        }

        hits.AcceptRect = new(new(boxX + 36, btnY0), new(boxX + 150, btnY1));
        hits.WalkAwayRect = new(new(boxX + 160, btnY0), new(boxX + 236, btnY1));
        DrawButton(hits.AcceptRect, "Accept Price [A]", cursorPos, 0x48);
        DrawButton(hits.WalkAwayRect, "Leave [Esc]", cursorPos, 0xE8);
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
