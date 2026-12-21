namespace ArenaRE;

/// <summary>Interactive classic Arena Logbook journal screen with paged scrolling and exit button.</summary>
[Level]
public class LogbookState(
    AppMenuHost host,
    AppWorldLifecycle lifecycle,
    AppLogbookRenderer renderer,
    WorldSession session) : State
{
    private const int LinesPerPage = LogbookDocument.LinesPerPage;

    private static readonly Box2i ExitRect = new(new(0x0107, 0x00B4), new(0x0127, 0x00C3));
    private static readonly Box2i MoreRect = new(new(260, 166), new(304, 178));

    private readonly ClassicPaletteFade fade = new();
    private readonly List<LogDisplayLine> wrappedLines = [];
    private Vec2i cursorPos;
    private int pageIndex;

    /// <summary>Gets whether the Logbook is running its palette upload or exit transition.</summary>
    public bool IsFading => fade.IsFading || fade.IsFadingOut;

    /// <summary>Gets the wrapped display lines for the player's journal entries.</summary>
    public IReadOnlyList<LogDisplayLine> WrappedLines => wrappedLines;

    /// <summary>Gets the active 0-based journal page index.</summary>
    public int PageIndex => pageIndex;

    /// <summary>Gets the total number of journal pages.</summary>
    public int PageCount => Math.Max(1, (wrappedLines.Count + LinesPerPage - 1) / LinesPerPage);

    /// <summary>Navigates directly to clamped 0-based page <paramref name="index"/>.</summary>
    public void SetPage(int index) => pageIndex = Math.Clamp(index, 0, PageCount - 1);

    /// <summary>Closes the Logbook and returns immediately to live 3D gameplay for Modern UI.</summary>
    public void ModernClose() => lifecycle.ResumeCurrentLevel();

    /// <inheritdoc />
    public override void Load()
    {
        cursorPos = new(160, 100);
        pageIndex = 0;

        if (host.IsModernUiActive)
            fade.Reset();
        else fade.StartFadeIn(1, ClassicPaletteFade.FastFadeRetraces);

        renderer.BuildLines(session, wrappedLines);
    }

    /// <inheritdoc />
    public override void Update(double delta)
    {
        cursorPos = host.CursorPosition;
        var wasFading = fade.IsFading || fade.IsFadingOut;
        fade.Update(delta);

        if (wasFading || fade.IsFading || fade.IsFadingOut)
            return;

        if (host.IsOverlayCapturingInput || host.Overlay.IsModernUiOwningScreen)
            return;

        var secondaryClick = host.CanAcceptRawClick && host.Mouse.IsSecondaryPressed();

        if (host.Controls.MenuCancel.WasPressed || host.Controls.MenuCloseLogbook.WasPressed || secondaryClick)
        {
            fade.StartFadeOut(lifecycle.ResumeCurrentLevel, 1, ClassicPaletteFade.FastFadeRetraces);
            return;
        }

        var maxPage = wrappedLines.Count == 0 ? 0 : (wrappedLines.Count - 1) / LinesPerPage;

        if (host.CanAcceptRawClick && host.Mouse.IsMainPressed())
        {
            HandleClick(maxPage);
            return;
        }

        if (wrappedLines.Count == 0)
            return;

        UpdateKeyboardPaging(maxPage);
    }

    /// <inheritdoc />
    public override void Render() => renderer.Render(fade, wrappedLines, pageIndex, cursorPos);

    private void HandleClick(int maxPage)
    {
        if (AppMenuHost.ContainsInclusive(ExitRect, cursorPos))
        {
            fade.StartFadeOut(lifecycle.ResumeCurrentLevel, 1, ClassicPaletteFade.FastFadeRetraces);
            return;
        }

        if (wrappedLines.Count == 0)
            return;

        if (AppMenuHost.ContainsInclusive(MoreRect, cursorPos))
        {
            if (pageIndex < maxPage)
                pageIndex++;
        }
        else if (pageIndex < maxPage)
            pageIndex++;
        else pageIndex = 0;
    }

    private void UpdateKeyboardPaging(int maxPage)
    {
        var controls = host.Controls;
        var nav = controls.MenuNavigate.DigitalStep;
        var pageStep = controls.MenuPage.DigitalStep;
        var pageForward = pageStep > 0 || nav.Y > 0 || nav.X > 0 || controls.MenuAdvance.WasPressed;
        var pageBackward = pageStep < 0 || nav.Y < 0 || nav.X < 0;

        if (pageForward && pageIndex < maxPage)
            pageIndex++;
        else if (pageBackward && pageIndex > 0)
            pageIndex--;
        else if (controls.MenuHome.WasPressed)
            pageIndex = 0;
        else if (controls.MenuEnd.WasPressed)
            pageIndex = maxPage;
    }
}
