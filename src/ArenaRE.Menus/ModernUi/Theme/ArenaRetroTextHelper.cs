namespace ArenaRE;

/// <summary>
/// Normalizes DOS hard-wrapped Arena narrative strings and chooses adaptive horizontal box widths
/// so short notices stay compact while multi-sentence story boxes flow horizontally like Classic Arena.
/// </summary>
public static class ArenaRetroTextHelper
{
    /// <summary>
    /// Strips classic color/page control bytes and reflows single DOS line wraps into smooth prose
    /// while preserving blank-line paragraph breaks.
    /// </summary>
    public static string ReflowDosText(string? raw) => ReflowDosText(raw, false);

    /// <summary>
    /// Strips classic color/page control bytes and reflows single DOS line wraps into smooth prose
    /// while preserving blank-line paragraph breaks (or all line breaks when <paramref name="preserveLineBreaks"/> is true).
    /// </summary>
    public static string ReflowDosText(string? raw, bool preserveLineBreaks)
    {
        if (string.IsNullOrEmpty(raw))
            return string.Empty;

        var sb = new StringBuilder(raw.Length);
        var pendingNewlines = 0;

        for (var i = 0; i < raw.Length; i++)
        {
            var ch = raw[i];

            if (ch == '\t')
            {
                if (i + 1 < raw.Length)
                    i++;

                continue;
            }

            if (ch == '\x0C')
                continue;

            if (ch is '\r' or '\n')
            {
                if (ch == '\r' && i + 1 < raw.Length && raw[i + 1] == '\n')
                    i++;

                pendingNewlines++;
                continue;
            }

            if (pendingNewlines > 0 && sb.Length > 0)
            {
                if (preserveLineBreaks || pendingNewlines >= 2)
                    sb.Append(pendingNewlines >= 2 ? "\n\n" : "\n");
                else if (sb[^1] != ' ')
                    sb.Append(' ');
            }

            pendingNewlines = 0;

            if (ch != ' ' || (sb.Length > 0 && sb[^1] is not (' ' or '\n')))
                sb.Append(ch);
        }

        return sb.ToString().Trim();
    }

    /// <summary>Computes an adaptive horizontal card width for <paramref name="text"/>.</summary>
    public static float ResolveNoticeWidth(string text) => text.Length switch
    {
        <= 75 => 460f,
        <= 165 => 660f,
        _ => 840f,
    };

    /// <summary>Computes centered alignment for brief notices and classic left-aligned prose for longer story boxes.</summary>
    public static Alignment ResolveNoticeAlignment(string text) =>
        text.Length > 100 || text.Contains('\n') ? Alignment.Left | Alignment.Top : Alignment.Center;
}
