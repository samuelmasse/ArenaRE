namespace ArenaRE;

/// <summary>Renders gameplay modal overlays over the 3D viewport and classic HUD (<c>OP.IMG</c>, camp, status, riddles, pickers).</summary>
[Level]
public class LevelPlayModalRenderer(
    AppArenaContent content,
    AppAudio audio,
    AppMenuHost menuHost,
    LevelPlayStatusModalRenderer statusRenderer,
    LevelPlayRiddleModalRenderer riddleRenderer,
    LevelPlayPickerModalRenderer pickerRenderer)
{
    private LevelPlayModalHits hits = new()
    {
        CampRects = [],
        QuitConfirmRects = [],
        MainQuestYesNoRects = [],
    };

    /// <summary>Gets the cached hit-test layout produced by the last modal render pass.</summary>
    public ref readonly LevelPlayModalHits Hits => ref hits;

    /// <summary>Gets the status detail text builder and renderer.</summary>
    public LevelPlayStatusModalRenderer StatusRenderer => statusRenderer;

    /// <summary>Returns whether player inventory slot <paramref name="slotIndex"/> appears in the Use Item bar-list.</summary>
    public bool IsInventorySlotUsable(int slotIndex) => pickerRenderer.IsInventorySlotUsable(slotIndex);

    /// <summary>Draws only the riddle question lines onto <paramref name="target"/> before inline input starts.</summary>
    public void DrawRiddleQuestionOnly(ClassicFramebuffer target, RiddlePromptState riddle) =>
        riddleRenderer.DrawRiddleQuestionOnly(target, riddle);

    /// <summary>Draws the submitted riddle answer onto <paramref name="target"/> without the blinking block caret.</summary>
    public void DrawRiddleAnswerText(ClassicFramebuffer target, RiddlePromptState riddle, string answer) =>
        riddleRenderer.DrawRiddleAnswerText(target, riddle, answer);

    /// <summary>Measures the current riddle caret span before polling a keyboard frame.</summary>
    public void MeasureRiddleCaretSpan(ClassicLineEdit edit, out int caretX, out int caretWidth) =>
        riddleRenderer.MeasureCaretSpan(edit, out caretX, out caretWidth);

    /// <summary>Applies classic riddle overflow XOR blinks and text glyphs to backing buffers.</summary>
    public void ApplyRiddleOverflowToBacking(
        RiddlePromptState riddle,
        ClassicLineEdit edit,
        int preKeyCaretX,
        int preKeyCaretWidth,
        byte[] worldHudNoCursor,
        ClassicFramebuffer drawPage) =>
        riddleRenderer.ApplyRiddleOverflowToBacking(
            riddle, edit, preKeyCaretX, preKeyCaretWidth, worldHudNoCursor, drawPage);

    /// <summary>Renders the active gameplay modal overlay and optional classic mouse cursor.</summary>
    public void Render(in PlayModalRenderContext ctx, in PlayModalEditContext edit)
    {
        DrawModalBody(in ctx, in edit);

        var hideCursor = ctx.Modal is ActivePlayModal.CampHoursPrompt
            or ActivePlayModal.StatusDetail
            or ActivePlayModal.MessageBox
            or ActivePlayModal.RiddlePrompt;

        var drawCursorPos = ctx.CursorPos;

        if (ctx.Modal == ActivePlayModal.MainQuestPrompt
            && !menuHost.IsModernUiActive
            && hits.MainQuestYesNoRects.Length >= 2)
        {
            drawCursorPos = ClassicUiBoxHelper.ClampOrWarpMenuCursor(
                ctx.CursorPos,
                edit.ModalOpenCursorPos,
                hits.MainQuestYesNoRects[0],
                hits.MainQuestYesNoRects[^1]);
        }
        else if (ctx.Modal is ActivePlayModal.CampRest or ActivePlayModal.CampRoomHoursConfirm
            && !menuHost.IsModernUiActive
            && hits.CampRects.Length >= 2)
        {
            drawCursorPos = ClassicUiBoxHelper.ClampOrWarpMenuCursor(
                ctx.CursorPos,
                edit.ModalOpenCursorPos,
                hits.CampRects[0],
                hits.CampRects[^1]);
        }
        else if (ctx.Modal == ActivePlayModal.QuitConfirm
            && !menuHost.IsModernUiActive
            && hits.QuitConfirmRects.Length >= 2)
        {
            drawCursorPos = ClassicUiBoxHelper.ClampOrWarpMenuCursor(
                ctx.CursorPos,
                edit.ModalOpenCursorPos,
                hits.QuitConfirmRects[0],
                hits.QuitConfirmRects[^1]);
        }

        if (ctx.DrawCursor && !hideCursor)
            menuHost.Ui.DrawCursor(menuHost.Screen, drawCursorPos);
    }

    private void DrawModalBody(in PlayModalRenderContext ctx, in PlayModalEditContext edit)
    {
        switch (ctx.Modal)
        {
            case ActivePlayModal.MessageBox:
                DrawMessageBox(in ctx, edit.MessageBox);
                break;
            case ActivePlayModal.Options:
                DrawOptionsPanel(ctx.DetailRings);
                break;
            case ActivePlayModal.QuitConfirm:
                DrawQuitConfirm(ctx.DetailRings, ctx.CursorPos);
                break;
            case ActivePlayModal.CampRest:
                DrawCampRestModal(ctx.CursorPos);
                break;
            case ActivePlayModal.CampHoursPrompt:
                DrawCampHoursPrompt(edit.CampHoursEdit);
                break;
            case ActivePlayModal.CampRoomHoursConfirm:
                DrawCampRoomHoursConfirmModal(ctx.CursorPos, ctx.PromptText);
                break;
            case ActivePlayModal.StatusDetail:
                statusRenderer.DrawStatusDetail();
                break;
            case ActivePlayModal.LootWindow:
                hits.ListLayout = pickerRenderer.DrawLootWindow(ctx.ActiveLootIndex, ctx.ListScroll, ctx.ListSelected, ctx.CursorPos);
                break;
            case ActivePlayModal.SpellPicker:
                hits.ListLayout = pickerRenderer.DrawSpellBarList(ctx.ListScroll, ctx.ListSelected, ctx.CursorPos);
                break;
            case ActivePlayModal.UseItemPicker:
                hits.ListLayout = pickerRenderer.DrawUseItemBarList(ctx.ListScroll, ctx.ListSelected, ctx.CursorPos);
                break;
            case ActivePlayModal.RiddlePrompt when edit.RiddlePrompt.HasValue && edit.RiddleEdit != null:
                riddleRenderer.DrawRiddlePrompt(edit.RiddlePrompt.Value, edit.RiddleEdit, out hits.LineEditTextRect);
                break;
            case ActivePlayModal.MainQuestPrompt:
                DrawMainQuestPromptModal(ctx.CursorPos, ctx.PromptText, edit.PromptUsesQuestOfferStyle);
                break;
            case ActivePlayModal.DeathScreen:
                DrawDeathScreen();
                break;
        }
    }

    private void DrawMessageBox(in PlayModalRenderContext ctx, PlayMessageBoxData? box)
    {
        var text = box?.Text ?? ctx.PromptText;

        if (string.IsNullOrEmpty(text))
            return;

        var ui = menuHost.Ui;
        var color = box?.TextColor ?? (byte)0x60;
        var margin = box?.Margin ?? 5;
        var clipBottom = box?.ClipBottom ?? ClassicFramebuffer.Height;
        ui.DrawMessageBox(menuHost.Screen, ui.MarbleTiles, ui.ArenaFont, text, color, margin, true, true, 0, 0, 0, clipBottom);
    }

    private void DrawQuitConfirm(int detailRings, Vec2i cursorPos)
    {
        DrawOptionsPanel(detailRings);
        var confirm = content.Catalog.Tables.Domains.UiScreens.CharCreation;
        var ui = menuHost.Ui;
        hits.QuitConfirmRects = ui.DrawStackedMenu(
            menuHost.Screen,
            ui.MarbleTiles,
            ui.FontA,
            confirm.GenderAndConfirm.ConfirmTitle,
            confirm.Menus.Confirm.Options,
            cursorPos,
            0xC0,
            0xC0,
            5,
            ClassicFramebuffer.Height);
    }

    private void DrawCampRestModal(Vec2i cursorPos)
    {
        var modals = content.Catalog.Tables.Domains.UiScreens.PlayUi.Modals;
        var ui = menuHost.Ui;
        hits.CampRects = ui.DrawStackedMenu(
            menuHost.Screen,
            ui.MarbleTiles,
            ui.FontA,
            modals.CampTitle,
            [modals.CampForAWhile, modals.CampUntilHealed],
            cursorPos,
            0x60,
            0xC0,
            5,
            ClassicFramebuffer.Height);
    }

    private void DrawCampRoomHoursConfirmModal(Vec2i cursorPos, string? promptText)
    {
        var modals = content.Catalog.Tables.Domains.UiScreens.PlayUi.Modals;
        var ui = menuHost.Ui;
        hits.CampRects = ui.DrawStackedMenu(
            menuHost.Screen,
            ui.MarbleTiles,
            ui.FontA,
            promptText ?? string.Empty,
            ResolveYesNoPromptOptions(true, modals),
            cursorPos,
            0x60,
            0xC0,
            5,
            ClassicFramebuffer.Height,
            leftAlignTitle: true);
    }

    private void DrawMainQuestPromptModal(Vec2i cursorPos, string? promptText, bool useQuestOfferStyle)
    {
        var modals = content.Catalog.Tables.Domains.UiScreens.PlayUi.Modals;
        var ui = menuHost.Ui;
        var font = useQuestOfferStyle ? ui.ArenaFont : ui.TeenyFont;
        var options = ResolveYesNoPromptOptions(useQuestOfferStyle, modals);
        var highlightColor = useQuestOfferStyle ? (byte)0xC0 : (byte)0xFC;
        hits.MainQuestYesNoRects = ui.DrawStackedMenu(
            menuHost.Screen,
            ui.MarbleTiles,
            font,
            promptText ?? string.Empty,
            options,
            cursorPos,
            0x60,
            highlightColor,
            5,
            ClassicFramebuffer.Height,
            leftAlignTitle: true);
    }

    private string[] ResolveYesNoPromptOptions(bool useQuestOfferStyle, PlayModalStrings modals)
    {
        if (useQuestOfferStyle)
        {
            var offerOptions = content.Catalog.Tables.Domains.UiScreens.ShopUi.QuestOfferOptions;

            if (offerOptions.Length >= 2)
                return offerOptions;
        }

        return [modals.ConfirmYes, modals.ConfirmNo];
    }

    private void DrawCampHoursPrompt(ClassicLineEdit? edit)
    {
        var ui = menuHost.Ui;
        var font = ui.ArenaFont ?? ui.TeenyFont ?? ui.FontA;

        if (font == null)
            return;

        var promptText = content.Catalog.Tables.Domains.UiScreens.PlayUi.Modals.CampHoursPrompt;
        ui.DrawMessageBox(
            menuHost.Screen,
            ui.MarbleTiles,
            font,
            promptText,
            0x60,
            10,
            centerX: true,
            centerY: true,
            posX: 0,
            posY: 0x44,
            minWidth: 0,
            maxClipHeight: LevelClassicHudRenderer.HudTopY);

        var typed = edit?.Text ?? string.Empty;

        if (!string.IsNullOrEmpty(typed))
            menuHost.Screen.DrawText(font, typed, new(0xFC, 0x44), 0x60);

        if (edit is { IsCursorVisible: true })
            DrawCampHoursCaret(font, edit, typed);

        hits.LineEditTextRect = new(new(0xFC, 0x44), new(0xFC + 20, 0x44 + 9));
    }

    private void DrawCampHoursCaret(ArenaFont font, ClassicLineEdit edit, string typed)
    {
        var caretIdx = Math.Clamp(edit.CursorIndex, 0, typed.Length);
        var caretX = 0xFC + edit.MeasurePrefixWidth(font, caretIdx);
        var chUnder = caretIdx < typed.Length ? typed[caretIdx] : '\0';
        var caretW = chUnder > ' ' ? font.GetGlyphWidth(chUnder) : font.SpaceWidth;
        var caretH = Math.Max(1, font.Height - 1);
        var pixels = menuHost.Screen.Pixels;

        for (var row = 0; row < caretH; row++)
        {
            var py = 0x44 + row;
            if ((uint)py >= ClassicFramebuffer.Height) continue;
            var rowBase = py * ClassicFramebuffer.Width;
            for (var col = 0; col < caretW; col++)
            {
                var px = caretX + col;
                if ((uint)px < ClassicFramebuffer.Width) pixels[rowBase + px] ^= 0x60;
            }
        }
    }

    private void DrawDeathScreen()
    {
        var ui = menuHost.Ui;
        ui.DrawMessageBox(
            menuHost.Screen,
            ui.MarbleTiles,
            ui.ArenaFont,
            "You have died.\rPress any key to continue.",
            0xFC,
            8,
            true,
            true,
            0,
            0,
            180,
            LevelClassicHudRenderer.HudTopY);
    }

    private void DrawOptionsPanel(int detailRings)
    {
        var framebuffer = menuHost.Screen;
        var ui = menuHost.Ui;
        var op = menuHost.Assets.TryGetImage("OP.IMG");

        if (op != null)
            framebuffer.DrawImage(op);
        else ui.DrawNineSliceBox(framebuffer, ui.MarbleTiles, 0, 0, 320, LevelClassicHudRenderer.HudTopY);

        framebuffer.FillRect(new(new(45, 91), new(65, 100)), 0x70);
        framebuffer.FillRect(new(new(118, 91), new(138, 100)), 0x70);
        var font = ui.ArenaFont;

        if (font != null)
        {
            framebuffer.DrawTextCentered(font, audio.SfxVolumeLevel.ToString(), 54, 92, 0xA5);
            framebuffer.DrawTextCentered(font, audio.MusicVolumeLevel.ToString(), 127, 92, 0xA5);
        }

        framebuffer.FillRect(new(new(203, 94), new(303, 97)), 0x70);
        var fillW = detailRings >= LevelClassic3DRenderer.MinDetailRings
            ? Math.Clamp((detailRings - LevelClassic3DRenderer.MinDetailRings) * 5, 0, 100)
            : Math.Clamp(audio.DetailLevel, 0, 100);

        if (fillW > 0)
            framebuffer.FillRect(new(new(203, 94), new(203 + fillW, 97)), 0xA5);
    }
}
