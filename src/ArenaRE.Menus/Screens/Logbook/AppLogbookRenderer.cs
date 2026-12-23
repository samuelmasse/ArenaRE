namespace ArenaRE;

/// <summary>Formats logbook journal entries and renders pages onto the classic 320x200 framebuffer.</summary>
[App]
public class AppLogbookRenderer(AppArenaContent content, AppMenuHost host)
{
    private const int LinesPerPage = LogbookDocument.LinesPerPage;
    private const int LogTextX = 0x1E;
    private const int LogTextStartY = 0x1E;
    private const int LogLineStepY = 8;
    private const int LogWrapWidthPx = 256;
    private const int LogMoreX = 0x010E;
    private const int LogMoreY = 0x00AA;
    private const int LogEmptyCenterX = 0x00A0;
    private const int LogEmptyY = 0x0064;

    /// <summary>Populates <paramref name="wrappedLines"/> with formatted entries from <paramref name="session"/>.</summary>
    public void BuildLines(WorldSession session, List<LogDisplayLine> wrappedLines)
    {
        wrappedLines.Clear();
        var font = host.Ui.TeenyFont;

        if (font == null)
            return;

        if (!session.State.Archive.Logbook.IsEmpty)
        {
            var parsed = session.State.Archive.Logbook.ParseEntries();

            for (var i = 0; i < parsed.Count; i++)
                AppendSingleEntry(wrappedLines, font, parsed[i].DateHeader, parsed[i].Body);

            return;
        }

        AppendLegacyEntries(wrappedLines, font, session.Player.Pack.LogbookEntries);
    }

    /// <summary>Renders the active logbook page, empty notice, pagination prompt, and cursor.</summary>
    public void Render(ClassicPaletteFade fade, List<LogDisplayLine> wrappedLines, int pageIndex, Vec2i cursorPos)
    {
        var screen = host.Screen;
        var bg = host.Assets.TryGetImage("LOGBOOK.IMG");

        if (bg?.Palette != null)
            screen.SetPalette(bg.Palette);
        else if (host.Assets.WorldPalette != null)
            screen.SetPalette(host.Assets.WorldPalette);

        screen.Clear(0);

        if (fade.IsFadingIn)
        {
            host.Presenter.Present(screen, fade);
            return;
        }

        if (bg != null)
            screen.DrawImage(bg);

        DrawPageContent(screen, wrappedLines, pageIndex);
        host.Ui.DrawCursor(screen, cursorPos);
        host.Presenter.Present(screen, fade);
    }

    private void DrawPageContent(ClassicFramebuffer screen, List<LogDisplayLine> wrappedLines, int pageIndex)
    {
        var texts = content.Catalog.Tables.Domains.UiScreens.PlayUi.SaveAndLog;

        if (wrappedLines.Count == 0)
        {
            if (host.Ui.FontA != null)
                screen.DrawTextCentered(host.Ui.FontA, texts.LogEmpty, LogEmptyCenterX, LogEmptyY, LogbookDocument.EmptyColor);

            return;
        }

        if (host.Ui.TeenyFont == null)
            return;

        var start = pageIndex * LinesPerPage;
        var rowY = LogTextStartY;

        for (var i = 0; i < LinesPerPage && start + i < wrappedLines.Count; i++)
        {
            var line = wrappedLines[start + i];

            if (line.Color == LogbookDocument.DateColor)
                rowY += LogLineStepY;

            if (line.Text.Length > 0)
                screen.DrawText(host.Ui.TeenyFont, line.Text, new(LogTextX, rowY), line.Color);

            rowY += LogLineStepY;
        }

        if (start + LinesPerPage < wrappedLines.Count)
            screen.DrawText(host.Ui.TeenyFont, texts.LogMoreLabel, new(LogMoreX, LogMoreY), LogbookDocument.MoreColor);
    }

    private static void AppendLegacyEntries(List<LogDisplayLine> wrappedLines, ArenaFont font, IReadOnlyList<string> entries)
    {
        for (var i = 0; i < entries.Count; i++)
        {
            var raw = entries[i];

            if (string.IsNullOrWhiteSpace(raw))
                continue;

            var trimmed = raw.Trim();

            if (trimmed[0] == '&')
            {
                var afterAmp = trimmed[1..];
                var nl = afterAmp.IndexOfAny(['\r', '\n']);

                if (nl >= 0)
                    AppendSingleEntry(wrappedLines, font, afterAmp[..nl].Trim(), afterAmp[(nl + 1)..].Trim());
                else AppendSingleEntry(wrappedLines, font, afterAmp.Trim(), string.Empty);
            }
            else AppendSingleEntry(wrappedLines, font, string.Empty, trimmed);
        }
    }

    private static void AppendSingleEntry(List<LogDisplayLine> wrappedLines, ArenaFont font, string dateHeader, string body)
    {
        if (!string.IsNullOrWhiteSpace(dateHeader))
        {
            var dateWrapped = ClassicFramebuffer.WrapText(font, dateHeader, LogWrapWidthPx);

            for (var d = 0; d < dateWrapped.Count; d++)
                wrappedLines.Add(new(dateWrapped[d], LogbookDocument.DateColor));
        }

        if (!string.IsNullOrWhiteSpace(body))
        {
            var formatted = body.Contains('\n')
                ? body
                : TextFormattingRules.WrapDosText(
                    TextFormattingRules.CollapseTextSpaces(TextFormattingRules.ReplaceNewlinesWithSpaces(body)),
                    TextFormattingRules.DefaultWrapWidth);
            var bodyLines = formatted.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');

            for (var b = 0; b < bodyLines.Length; b++)
                wrappedLines.Add(new(bodyLines[b], LogbookDocument.BodyColor));
        }
    }
}
