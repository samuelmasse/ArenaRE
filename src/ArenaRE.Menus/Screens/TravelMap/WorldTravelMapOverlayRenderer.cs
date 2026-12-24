namespace ArenaRE;

/// <summary>Renders travel map search modals, unwell warning prompts, traveling horse animation, and dungeon splashes.</summary>
[World]
public class WorldTravelMapOverlayRenderer(
    AppArenaContent content,
    AppMenuHost host,
    AppTravelMapAssets travelAssets,
    WorldSession session,
    WorldTravelMapRuntime runtime)
{
    private TravelMapCatalog TravelCat => content.Catalog.Tables.Domains.UiScreens.TravelMap;

    /// <summary>Draws the Find-location parchment input box.</summary>
    public void RenderSearchInputModal()
    {
        var text = $"{TravelCat.GuardMessages.SearchPrompt}\r{new string(' ', 37)}\r";
        host.Ui.DrawMessageBox(
            host.Screen,
            host.Ui.ParchTiles,
            host.Ui.ArenaFont,
            text,
            WorldTravelMapRenderer.MapDefaultTextColor,
            10,
            true,
            true,
            0,
            0,
            0,
            ClassicFramebuffer.Height);
    }

    /// <summary>Draws the live Find-location typed text and classic XOR blinking block caret over the parchment box.</summary>
    public void DrawSearchInputEdit(ClassicLineEdit edit, bool includeCaret)
    {
        var font = host.Ui.ArenaFont;

        if (font == null)
            return;

        const int editX = 0x55;
        const int editY = 0x64;
        const byte textColor = WorldTravelMapRenderer.MapDefaultTextColor;
        var text = edit.Text;

        if (text.Length > 0)
            host.Screen.DrawText(font, text, new(editX, editY), textColor);

        if (!includeCaret || !edit.IsCursorVisible)
            return;

        var caretX = editX + edit.MeasurePrefixWidth(font, edit.CursorIndex);
        var chUnder = edit.CursorIndex < text.Length ? text[edit.CursorIndex] : ' ';
        var caretW = chUnder > ' ' ? font.GetGlyphWidth(chUnder) : font.SpaceWidth;
        var caretH = Math.Max(1, font.Height - 1);
        var pixels = host.Screen.Pixels;

        for (var row = 0; row < caretH; row++)
        {
            var py = editY + row;

            if ((uint)py >= ClassicFramebuffer.Height)
                continue;

            var rowOff = py * ClassicFramebuffer.Width;

            for (var col = 0; col < caretW; col++)
            {
                var px = caretX + col;

                if ((uint)px < ClassicFramebuffer.Width)
                    pixels[rowOff + px] ^= textColor;
            }
        }
    }

    /// <summary>Draws the fallback visible-location picker list window.</summary>
    public void RenderSearchListWindow()
    {
        runtime.Hits.SearchListLayout = host.Ui.DrawListWindow(
            host.Screen,
            ArenaListKind.TravelSearch,
            null,
            runtime.SearchListLabels,
            runtime.Modal.SearchListScroll,
            runtime.Modal.SearchListSelected,
            runtime.View.CursorPos);
    }

    /// <summary>Draws the unwell travel Yes/No stacked parchment menu.</summary>
    public void RenderUnwellConfirmMenu()
    {
        var modals = content.Catalog.Tables.Domains.UiScreens.PlayUi.Modals;
        runtime.Hits.StackedMenuRects = host.Ui.DrawStackedMenu(
            host.Screen,
            host.Ui.ParchTiles,
            host.Ui.FontA,
            runtime.Modal.NoticeText,
            [modals.ConfirmYes, modals.ConfirmNo],
            runtime.View.CursorPos,
            WorldTravelMapRenderer.MapDefaultTextColor,
            0x01,
            6,
            ClassicFramebuffer.Height);
    }

    /// <summary>Draws the overland travel <c>TAMRIEL.MNU</c> backdrop with <c>HORSE.DFA</c> or fallback <c>TRAVEL.CFA</c>.</summary>
    public void RenderTravelingFrame()
    {
        RenderTravelingBackdropOnly();

        if (runtime.Transition.TravelAnimFrame < 0)
            return;

        var horse = travelAssets.TravelHorseDfa;

        if (horse != null && horse.Frames.Count > 0)
        {
            var frame = horse.Frames[runtime.Transition.TravelAnimFrame % horse.Frames.Count];
            host.Screen.DrawBufferAt(frame, horse.Size, horse.Offset, true);
            return;
        }

        var cfa = travelAssets.TravelFallbackCfa;

        if (cfa != null && cfa.Frames.Count > 0)
        {
            var frame = cfa.Frames[runtime.Transition.TravelAnimFrame % cfa.Frames.Count];
            var pos = new Vec2i((ClassicFramebuffer.Width - cfa.Size.X) >> 1, (ClassicFramebuffer.Height - cfa.Size.Y) >> 1);
            host.Screen.DrawBufferAt(frame, cfa.Size, pos, true);
        }
    }

    /// <summary>Draws the arrival notice parchment box over the plain Tamriel travel backdrop.</summary>
    public void RenderArrivalNotice()
    {
        RenderTravelingBackdropOnly();
        host.Ui.DrawMessageBox(
            host.Screen,
            host.Ui.ParchTiles,
            host.Ui.TeenyFont,
            runtime.Modal.ArrivalText,
            WorldTravelMapRenderer.MapDefaultTextColor,
            8,
            true,
            true,
            0,
            0,
            260,
            ClassicFramebuffer.Height);
    }

    /// <summary>Draws a main-quest dungeon splash image and its centered caption lines.</summary>
    public void RenderDungeonSplash()
    {
        host.Screen.Clear(0);
        var img = !string.IsNullOrEmpty(runtime.Modal.SplashImageName)
            ? host.Assets.TryGetImage(runtime.Modal.SplashImageName)
            : null;

        if (img != null)
        {
            session.State.Carryover.Render.CaptureScratchTierWindowForTransition(img.Pixels, WorldRenderCarryover.ScratchTierBaseOffset);

            if (img.Palette != null)
                host.Screen.SetPalette(img.Palette);

            host.Screen.DrawImage(img);
        }

        var font = host.Ui.TeenyFont ?? host.Ui.ArenaFont ?? host.Ui.FontA;
        var lines = runtime.Modal.SplashLines;

        if (lines.Length == 0 || font == null)
            return;

        var y = 0x0085;

        for (var i = 0; i < lines.Length; i++)
        {
            if (!string.IsNullOrEmpty(lines[i]))
                host.Screen.DrawTextCentered(font, lines[i], 0x00A0, y, 0xFF);

            y += 9;
        }
    }

    private void RenderTravelingBackdropOnly()
    {
        host.Screen.Clear(0);
        var map = host.Assets.TryGetImage(TravelCat.Assets.TamrielMnuName);

        if (map != null)
        {
            if (map.Palette != null)
                host.Screen.SetPalette(map.Palette);

            host.Screen.DrawImage(map);
        }
    }
}
