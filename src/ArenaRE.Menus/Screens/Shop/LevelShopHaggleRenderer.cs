namespace ArenaRE;

/// <summary>Renders classic <c>MENUSCRN.IMG</c> haggle strips and panel-style repair/identify negotiation modals.</summary>
[Level]
public class LevelShopHaggleRenderer(AppMenuHost menuHost, LevelShopModalRenderer modals)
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
            modals.DrawButton(hits.SubmitRect, "Offer", cursorPos, 0xFE);
            modals.DrawButton(hits.AltRect, haggle.IsRepairDaysInput ? "Edit Gold" : "Edit Days", cursorPos, 0xFC);
            modals.DrawButton(hits.AcceptRect, "Accept", cursorPos, 0x48);
            modals.DrawButton(hits.WalkAwayRect, "Leave", cursorPos, 0xE8);
            return;
        }

        if (haggle.CanCounterOffer)
        {
            hits.SubmitRect = new(new(boxX + 10, btnY0), new(boxX + 94, btnY1));
            hits.AcceptRect = new(new(boxX + 98, btnY0), new(boxX + 186, btnY1));
            hits.WalkAwayRect = new(new(boxX + 190, btnY0), new(boxX + 262, btnY1));
            modals.DrawButton(hits.SubmitRect, "Offer [Ent]", cursorPos, 0xFE);
            modals.DrawButton(hits.AcceptRect, "Accept [A]", cursorPos, 0x48);
            modals.DrawButton(hits.WalkAwayRect, "Leave [Esc]", cursorPos, 0xE8);
            return;
        }

        hits.AcceptRect = new(new(boxX + 36, btnY0), new(boxX + 150, btnY1));
        hits.WalkAwayRect = new(new(boxX + 160, btnY0), new(boxX + 236, btnY1));
        modals.DrawButton(hits.AcceptRect, "Accept Price [A]", cursorPos, 0x48);
        modals.DrawButton(hits.WalkAwayRect, "Leave [Esc]", cursorPos, 0xE8);
    }
}
