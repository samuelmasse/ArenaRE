namespace ArenaRE;

/// <summary>Renders the classic 320x200 Arena Title Menu, low-disk notice, and dissolve transitions.</summary>
[App]
public class AppTitleMenuRenderer(AppMenuHost host)
{
    /// <summary>Applies the menu graphic palette (or world palette fallback) to the classic framebuffer.</summary>
    public void ApplyPalette(ImgGraphic? menuImage)
    {
        var screen = host.Screen;

        if (menuImage?.Palette != null)
            screen.SetPalette(menuImage.Palette);
        else if (host.Assets.WorldPalette != null)
            screen.SetPalette(host.Assets.WorldPalette);
    }

    /// <summary>Draws the title backdrop, optional low-disk warning box, and optional cursor.</summary>
    public void RenderMenuPixels(in TitleMenuUiState state, bool drawWarning, bool drawCursor)
    {
        var screen = host.Screen;
        screen.Clear(0);

        if (state.MenuImage != null)
            screen.DrawImage(state.MenuImage);

        if (drawWarning)
        {
            host.Ui.DrawMessageBox(
                screen,
                host.Ui.MarbleTiles ?? host.Ui.ParchTiles,
                host.Ui.FontA ?? host.Ui.ArenaFont,
                state.LowDiskMessage,
                0x01,
                8,
                true,
                true,
                0,
                0,
                220,
                ClassicFramebuffer.Height);
        }

        if (drawCursor)
            host.Ui.DrawCursor(screen, state.CursorPosition);
    }

    /// <summary>Renders and presents the active title menu frame through <paramref name="fade"/>.</summary>
    public void RenderFrame(in TitleMenuUiState state, ClassicPaletteFade fade)
    {
        var screen = host.Screen;

        if (host.Overlay.IsModernUiOwningScreen)
        {
            screen.Clear(0);
            host.Presenter.Present(screen, fade);
            return;
        }

        if (host.Dissolve.IsActive)
        {
            host.Dissolve.ApplyTo(screen);

            if (!fade.IsFading || fade.IsFadingOut)
                host.Ui.DrawCursor(screen, state.CursorPosition);

            host.Presenter.Present(screen, fade);
            return;
        }

        RenderMenuPixels(state, state.ShowLowDiskWarning, !fade.IsFading || fade.IsFadingOut);
        host.Presenter.Present(screen, fade);
    }

    /// <summary>Starts a pixel dissolve dismissing the low-disk warning dialog.</summary>
    public void StartLowDiskDismissDissolve(ref TitleMenuUiState state, TitleMenuBuffers buffers)
    {
        var screen = host.Screen;
        RenderMenuPixels(state, true, false);
        screen.Pixels.CopyTo(buffers.DissolveFrom);
        state.ShowLowDiskWarning = false;
        RenderMenuPixels(state, false, false);
        screen.Pixels.CopyTo(buffers.DissolveTo);
        host.Dissolve.Start(buffers.DissolveFrom, buffers.DissolveTo);
    }
}
