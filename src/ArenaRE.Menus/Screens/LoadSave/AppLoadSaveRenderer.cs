namespace ArenaRE;

/// <summary>Renders the classic 10-slot Load/Save overlay, slot text rows, XOR caret, and disk-access banner dissolve.</summary>
[App]
public class AppLoadSaveRenderer(AppArenaContent content, AppMenuHost host, AppScopeMount scopeMount)
{
    private const int SlotCount = DosSaveCodec.SlotCount;
    private const int SlotRowMinX = 5;
    private const int SlotRowMaxX = 315;
    private const int SlotRowStartY = 4;
    private const int SlotRowStrideY = 14;
    private const int SlotBoxFillHeight = 6;
    private const int SlotEditTextX = 15;
    private const int SlotEditBoxMaxX = 314;
    private const int SlotEditBoxHeight = 9;
    private const byte NoticeTextColor = 0xD4;

    /// <summary>Returns the inclusive clickable hit rectangle for save slot <paramref name="index"/>.</summary>
    public static Box2i GetSlotRowRect(int index) =>
        new(new(4, 2 + index * SlotRowStrideY), new(316, 15 + index * SlotRowStrideY));

    /// <summary>Renders and presents the active load/save screen frame.</summary>
    public void RenderFrame(LoadSaveBuffers buffers, in LoadSaveUiState uiState, in LoadSaveEditState editState)
    {
        var screen = host.Screen;

        if (host.Overlay.IsModernUiOwningScreen)
        {
            RenderModernUiBackdrop(screen, buffers, in uiState);
            return;
        }

        if (host.Dissolve.IsActive)
        {
            host.Dissolve.ApplyTo(screen);
            host.Presenter.Present(screen, buffers.Fade);
            return;
        }

        if (buffers.Fade.IsFullHold)
        {
            buffers.DissolveToPixels.AsSpan().CopyTo(screen.Pixels);
            host.Presenter.Present(screen, buffers.Fade);
            return;
        }

        if (uiState.ReturnToTitle && buffers.Fade.IsFadingIn)
        {
            RenderTitleEntryPaletteUpload(screen, buffers);
            return;
        }

        RenderSlotsBase(
            buffers, uiState, editState,
            editState.EditingLabel, editState.EditingLabel && editState.CursorBlinkOn, !editState.EditingLabel);

        if (!string.IsNullOrEmpty(uiState.NoticeText))
        {
            var color = uiState.SaveRefused ? NoticeTextColor : (byte)0x0F;
            var clipBottom = uiState.ReturnToTitle ? ClassicFramebuffer.Height : LevelClassicHudRenderer.HudTopY;
            host.Ui.DrawMessageBox(
                screen, host.Ui.MarbleTiles, host.Ui.ArenaFont, uiState.NoticeText, color, 5, true, true, 0, 0, 0,
                clipBottom);
        }

        host.Presenter.Present(screen, buffers.Fade);
    }

    private void RenderTitleEntryPaletteUpload(ClassicFramebuffer screen, LoadSaveBuffers buffers)
    {
        screen.Clear(0);
        var bg = host.Assets.TryGetImage("LOADSAVE.IMG") ?? host.Assets.TryGetImage("MENU.IMG");

        if (bg?.Palette != null)
            screen.SetPalette(bg.Palette);
        else if (host.Assets.WorldPalette != null)
            screen.SetPalette(host.Assets.WorldPalette);

        host.Presenter.Present(screen, buffers.Fade);
    }

    private void RenderModernUiBackdrop(ClassicFramebuffer screen, LoadSaveBuffers buffers, in LoadSaveUiState uiState)
    {
        if (!uiState.ReturnToTitle && host.RenderSettings.IsModern && scopeMount.ActiveLevel is { } level)
        {
            var modern = level.Get<LevelModernRenderer>();

            if (modern is { CanRender: true })
            {
                var detailRings = level.Get<LevelClassic3DRenderer>().DetailRings;
                modern.RenderModernUiScene(
                    screen.PaletteRgba8,
                    detailRings,
                    0f,
                    blankViewport: false,
                    drawLiveOverlays: true,
                    drawWeapon: modern.IsWeaponDrawn);
                return;
            }
        }

        screen.Clear(0);
        host.Presenter.Present(screen, buffers.Fade);
    }

    /// <summary>Starts the classic pixel dissolve displaying the disk-access loading/saving banner.</summary>
    public void StartDiskAccessBannerDissolve(
        LoadSaveBuffers buffers,
        in LoadSaveUiState uiState,
        in LoadSaveEditState editState,
        bool keepEditRowLeftAligned,
        bool drawCursor,
        int bannerClipBottom,
        Action onComplete)
    {
        var screen = host.Screen;
        var showFromCaret = keepEditRowLeftAligned && editState.CursorBlinkOn;
        RenderSlotsBase(buffers, uiState, editState, keepEditRowLeftAligned, showFromCaret, drawCursor);
        screen.Pixels.CopyTo(buffers.DissolveFromPixels);

        if (showFromCaret)
            RenderSlotsBase(buffers, uiState, editState, keepEditRowLeftAligned, false, drawCursor);

        var bannerText = content.Catalog.Tables.Domains.UiScreens.PlayUi.SaveAndLog.LoadingBanner;
        host.Ui.DrawMessageBox(
            screen,
            host.Ui.MarbleTiles,
            host.Ui.ArenaFont,
            bannerText,
            NoticeTextColor,
            5,
            true,
            true,
            0,
            0,
            0,
            bannerClipBottom);
        screen.Pixels.CopyTo(buffers.DissolveToPixels);

        buffers.PendingBannerCompleteAction = onComplete;
        host.Dissolve.Start(buffers.DissolveFromPixels, buffers.DissolveToPixels);
    }

    /// <summary>Renders the cursorless load/save slot backdrop for classic in-game cancel handoff.</summary>
    public byte[] CaptureExitResumePixels(
        LoadSaveBuffers buffers, in LoadSaveUiState uiState, in LoadSaveEditState editState)
    {
        RenderSlotsBase(buffers, uiState, editState, false, false, false);
        return [.. host.Screen.Pixels];
    }

    /// <summary>Starts the classic pixel dissolve displaying a load/save notice box over the slot list.</summary>
    public void StartNoticeDissolveIn(
        LoadSaveBuffers buffers,
        in LoadSaveUiState uiState,
        in LoadSaveEditState editState,
        string noticeText,
        bool saveRefused)
    {
        var screen = host.Screen;
        RenderSlotsBase(buffers, uiState, editState, false, false, true);
        screen.Pixels.CopyTo(buffers.DissolveFromPixels);
        var color = saveRefused ? NoticeTextColor : (byte)0x0F;
        var clipBottom = uiState.ReturnToTitle ? ClassicFramebuffer.Height : LevelClassicHudRenderer.HudTopY;
        host.Ui.DrawMessageBox(
            screen, host.Ui.MarbleTiles, host.Ui.ArenaFont, noticeText, color, 5, true, true, 0, 0, 0,
            clipBottom);
        screen.Pixels.CopyTo(buffers.DissolveToPixels);
        buffers.PendingBannerCompleteAction = null;
        host.Dissolve.Start(buffers.DissolveFromPixels, buffers.DissolveToPixels);
    }

    /// <summary>Starts the classic pixel dissolve dismissing a load/save notice box back to the slot list.</summary>
    public void StartNoticeDissolveOut(
        LoadSaveBuffers buffers,
        in LoadSaveUiState uiState,
        in LoadSaveEditState editState,
        Action onComplete)
    {
        var screen = host.Screen;
        RenderSlotsBase(buffers, uiState, editState, false, false, true);
        screen.Pixels.CopyTo(buffers.DissolveToPixels);
        var color = uiState.SaveRefused ? NoticeTextColor : (byte)0x0F;
        var clipBottom = uiState.ReturnToTitle ? ClassicFramebuffer.Height : LevelClassicHudRenderer.HudTopY;
        host.Ui.DrawMessageBox(
            screen, host.Ui.MarbleTiles, host.Ui.ArenaFont, uiState.NoticeText ?? string.Empty, color, 5, true, true,
            0, 0, 0, clipBottom);
        screen.Pixels.CopyTo(buffers.DissolveFromPixels);
        buffers.PendingBannerCompleteAction = onComplete;
        host.Dissolve.Start(buffers.DissolveFromPixels, buffers.DissolveToPixels);
    }

    private void RenderSlotsBase(
        LoadSaveBuffers buffers,
        in LoadSaveUiState uiState,
        in LoadSaveEditState editState,
        bool keepEditRowLeftAligned,
        bool showEditCaret,
        bool drawCursor)
    {
        var screen = host.Screen;
        var bg = host.Assets.TryGetImage("LOADSAVE.IMG") ?? host.Assets.TryGetImage("MENU.IMG");

        if (buffers.HasBackdrop)
        {
            buffers.BackdropPixels.AsSpan().CopyTo(screen.Pixels);

            if (bg != null)
                screen.DrawImage(bg);
        }
        else DrawStandaloneBackdrop(screen, bg);

        DrawSlotRows(screen, buffers.Slots, uiState, editState, keepEditRowLeftAligned, showEditCaret);

        if (drawCursor)
            host.Ui.DrawCursor(screen, uiState.CursorPos);
    }

    private void DrawStandaloneBackdrop(ClassicFramebuffer screen, ImgGraphic? bg)
    {
        screen.Clear(0);

        if (bg != null)
        {
            if (bg.Palette != null)
                screen.SetPalette(bg.Palette);
            else if (host.Assets.WorldPalette != null)
                screen.SetPalette(host.Assets.WorldPalette);

            screen.DrawImage(bg);
        }
        else if (host.Assets.WorldPalette != null)
            screen.SetPalette(host.Assets.WorldPalette);
    }

    private void DrawSlotRows(
        ClassicFramebuffer screen,
        SaveSlotSummary[] slots,
        in LoadSaveUiState uiState,
        in LoadSaveEditState editState,
        bool keepEditRowLeftAligned,
        bool showEditCaret)
    {
        var font = host.Ui.ArenaFont;

        if (font == null)
            return;

        for (var i = 0; i < Math.Min(SlotCount, slots.Length); i++)
        {
            var rowY = SlotRowStartY + SlotRowStrideY * i;
            screen.FillRect(new(new(SlotRowMinX, rowY), new(SlotRowMaxX, rowY + SlotBoxFillHeight)), 0);

            if (keepEditRowLeftAligned && i == uiState.SelectedIndex)
            {
                screen.FillRect(new(new(SlotRowMinX, rowY), new(SlotEditBoxMaxX, rowY + SlotEditBoxHeight)), 0);
                var draft = editState.DraftLabel ?? string.Empty;
                screen.DrawText(font, draft, new(SlotEditTextX, rowY), 0x0F);

                if (showEditCaret)
                    XorEditCaret(screen, font, draft, editState.CaretPos, SlotEditTextX, rowY, 0x0F);

                continue;
            }

            var label = string.IsNullOrEmpty(slots[i].Label) ? "EMPTY" : slots[i].Label;
            screen.DrawTextCentered(font, label, 160, rowY, 0x0F);
        }
    }

    private static void XorEditCaret(
        ClassicFramebuffer screen,
        ArenaFont font,
        string text,
        int caretIndex,
        int editX,
        int editY,
        byte xorColor)
    {
        var clampedIdx = Math.Clamp(caretIndex, 0, text.Length);
        var prefixW = font.MeasureText(text.AsSpan(0, clampedIdx));
        var curChar = clampedIdx < text.Length ? text[clampedIdx] : ' ';
        var cursorW = curChar > ' '
            ? font.MeasureText(text.AsSpan(clampedIdx, 1))
            : font.MeasureText(" ");
        var rows = Math.Max(1, font.Height - 1);
        var startX = editX + prefixW;
        var pixels = screen.Pixels;

        for (var r = 0; r < rows; r++)
        {
            var py = editY + r;

            if ((uint)py >= ClassicFramebuffer.Height)
                continue;

            var rowOff = py * ClassicFramebuffer.Width;

            for (var c = 0; c < cursorW; c++)
            {
                var px = startX + c;

                if ((uint)px < ClassicFramebuffer.Width)
                    pixels[rowOff + px] ^= xorColor;
            }
        }
    }
}
