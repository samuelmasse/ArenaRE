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

    /// <inheritdoc />
    public override void Load()
    {
        cursorPos = new(160, 100);
        pageIndex = 0;
        fade.StartFadeIn(1, ClassicPaletteFade.FastFadeRetraces);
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

        if (host.IsOverlayCapturingInput)
            return;

        var secondaryClick = host.CanAcceptRawClick && host.Mouse.IsSecondaryPressed();

        if (host.Keyboard.IsKeyPressed(Keys.Escape) || host.Keyboard.IsKeyPressed(Keys.L) || secondaryClick)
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
        var pageForward = host.Keyboard.IsKeyPressedRepeated(Keys.PageDown)
            || host.Keyboard.IsKeyPressedRepeated(Keys.Down)
            || host.Keyboard.IsKeyPressedRepeated(Keys.Right)
            || host.Keyboard.IsKeyPressed(Keys.Space);
        var pageBackward = host.Keyboard.IsKeyPressedRepeated(Keys.PageUp)
            || host.Keyboard.IsKeyPressedRepeated(Keys.Up)
            || host.Keyboard.IsKeyPressedRepeated(Keys.Left);

        if (pageForward && pageIndex < maxPage)
            pageIndex++;
        else if (pageBackward && pageIndex > 0)
            pageIndex--;
        else if (host.Keyboard.IsKeyPressed(Keys.Home))
            pageIndex = 0;
        else if (host.Keyboard.IsKeyPressed(Keys.End))
            pageIndex = maxPage;
    }
}
