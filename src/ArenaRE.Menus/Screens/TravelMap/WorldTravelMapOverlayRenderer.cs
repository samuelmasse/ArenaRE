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
        var text = $"{TravelCat.GuardMessages.SearchPrompt}\r\r{runtime.Modal.SearchQuery}_";
        host.Ui.DrawMessageBox(
            host.Screen,
            host.Ui.ParchTiles,
            host.Ui.FontA,
            text,
            WorldTravelMapRenderer.MapDefaultTextColor,
            8,
            true,
            true,
            0,
            0,
            240,
            ClassicFramebuffer.Height);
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
