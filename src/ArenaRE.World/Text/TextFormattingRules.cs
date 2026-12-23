namespace ArenaRE;

/// <summary>Pure template filtering, space collapsing, line wrapping, and string slicing helpers.</summary>
public static class TextFormattingRules
{
    /// <summary>Default line-wrap column width (60 columns).</summary>
    public const int DefaultWrapWidth = 0x3C;

    /// <summary>Picks one variant from <paramref name="variants"/> using <paramref name="rng"/>.</summary>
    public static string SelectTemplateVariant(IReadOnlyList<string> variants, ArenaRng rng)
    {
        if (variants.Count == 0)
            return string.Empty;

        var chosen = rng.Range(0, variants.Count);
        return variants[Math.Clamp(chosen, 0, variants.Count - 1)];
    }

    /// <summary>Filters raw template variant text, converting interior LF to space and dropping unsupported bytes.</summary>
    public static string FilterTemplateText(string rawText)
    {
        if (string.IsNullOrEmpty(rawText))
            return string.Empty;

        var chars = rawText.ToCharArray();
        var sb = new StringBuilder(chars.Length);
        var emitted = 0;

        for (var i = 0; i < chars.Length; i++)
        {
            var ch = chars[i];
            bool keep;

            if (ch == '%')
                keep = true;
            else
            {
                if (ch == '\n')
                {
                    if (emitted == 0)
                        continue;

                    ch = ' ';
                    chars[i] = ' ';
                }

                if (IsFilterPunctuation(ch))
                    keep = true;
                else if (ch == ' ')
                {
                    var next = i + 1 < chars.Length ? chars[i + 1] : '\0';
                    keep = emitted != 0 && next != ' ';
                }
                else
                    keep = ch != '\r' && IsAsciiAlnum(ch);
            }

            if (keep)
            {
                sb.Append(ch);
                emitted++;
            }
        }

        return sb.ToString();
    }

    /// <summary>Collapses runs of 2 or 3 consecutive spaces into a single space.</summary>
    public static string CollapseTextSpaces(string text)
    {
        if (string.IsNullOrEmpty(text))
            return text;

        var sb = new StringBuilder(text.Length);

        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];

            if (ch == ' ' && i + 1 < text.Length && text[i + 1] == ' ')
            {
                i++;

                if (i + 1 < text.Length && text[i + 1] == ' ')
                    i++;

                ch = text[i];
            }

            sb.Append(ch);
        }

        return sb.ToString();
    }

    /// <summary>Replaces all CR and LF characters with spaces.</summary>
    public static string ReplaceNewlinesWithSpaces(string text)
    {
        if (string.IsNullOrEmpty(text))
            return text;

        var sb = new StringBuilder(text.Length);

        for (var i = 0; i < text.Length; i++)
            sb.Append(text[i] is '\r' or '\n' ? ' ' : text[i]);

        return sb.ToString();
    }

    /// <summary>Wraps text at the last space within the default 60-column width.</summary>
    public static string WrapText(string text) => WrapText(text, DefaultWrapWidth);

    /// <summary>Wraps text in place at the last space within <paramref name="maxWidth"/> columns.</summary>
    public static string WrapText(string text, int maxWidth)
    {
        if (string.IsNullOrEmpty(text))
            return text;

        var width = maxWidth <= 0 ? DefaultWrapWidth : maxWidth;
        var chars = text.ToCharArray();
        var cursor = 0;
        var remaining = chars.Length;

        while (remaining > width)
        {
            var scan = cursor + width;
            var broke = false;

            while (scan > cursor)
            {
                if (chars[scan] == ' ')
                {
                    chars[scan] = '\n';
                    cursor = scan + 1;
                    remaining = chars.Length - cursor;
                    broke = true;
                    break;
                }

                scan--;
            }

            if (!broke)
            {
                var rel = chars.AsSpan(cursor + width).IndexOf(' ');

                if (rel < 0)
                    break;

                var nextSpace = cursor + width + rel;
                chars[nextSpace] = '\n';
                cursor = nextSpace + 1;
                remaining = chars.Length - cursor;
            }
        }

        return new string(chars);
    }

    /// <summary>Wraps <paramref name="text"/> in place using classic 60-column backward space scanning.</summary>
    public static string WrapDosText(string text) => WrapDosText(text, DefaultWrapWidth);

    /// <summary>Wraps <paramref name="text"/> in place using classic backward space scanning at <paramref name="wrapWidth"/>.</summary>
    public static string WrapDosText(string text, int wrapWidth)
    {
        if (string.IsNullOrEmpty(text) || wrapWidth <= 0 || text.Length <= wrapWidth)
            return text;

        var chars = text.ToCharArray();
        var cursor = 0;
        var remaining = chars.Length;

        while (remaining > wrapWidth)
        {
            cursor += wrapWidth;
            remaining -= wrapWidth;
            var limit = 0;

            while (cursor >= 0 && cursor < chars.Length)
            {
                if (chars[cursor] == ' ')
                {
                    chars[cursor] = '\n';
                    cursor++;
                    break;
                }

                cursor--;
                remaining++;
                limit++;

                if (limit > 4096 || cursor < 0)
                    return new string(chars);
            }
        }

        return new string(chars);
    }

    /// <summary>Truncates a formatted Tamriel date string immediately before " in the year".</summary>
    public static string TruncateDateBeforeYear(string formattedDate)
    {
        if (string.IsNullOrEmpty(formattedDate))
            return formattedDate;

        for (var i = 1; i + 4 < formattedDate.Length; i++)
        {
            if (formattedDate[i] == 'i'
                && formattedDate[i + 1] == 'n'
                && formattedDate[i + 2] == ' '
                && formattedDate[i + 3] == 't'
                && formattedDate[i + 4] == 'h')
            {
                return formattedDate[..(i - 1)];
            }
        }

        return formattedDate;
    }

    /// <summary>Extracts the leading whitespace-delimited word from <paramref name="text"/>.</summary>
    public static string ExtractFirstWord(string text)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;

        var space = text.IndexOf(' ');
        return space >= 0 ? text[..space] : text;
    }

    /// <summary>
    /// Extracts the leading word like classic <c>%fn</c>/<c>%fq</c> (<c>repne scasb</c> over <c>strlen</c> bytes),
    /// trimming the final character when no space is present.
    /// </summary>
    public static string ExtractFirstWordTruncating(string text)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;

        var space = text.IndexOf(' ');
        return space >= 0 ? text[..space] : text[..^1];
    }

    /// <summary>Returns a clamped entry from <paramref name="table"/>, or empty string if null or empty.</summary>
    public static string GetIndexed(string[]? table, int index) =>
        table == null || table.Length == 0 ? string.Empty : table[Math.Clamp(index, 0, table.Length - 1)];

    private static bool IsFilterPunctuation(char ch) => ch is '!' or '.' or '?' or '\'' or ',' or '_' or '-' or ':';
    private static bool IsAsciiAlnum(char ch) => ch is (>= '0' and <= '9') or (>= 'A' and <= 'Z') or (>= 'a' and <= 'z');
}
