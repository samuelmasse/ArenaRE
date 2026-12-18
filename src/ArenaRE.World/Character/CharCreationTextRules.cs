namespace ArenaRE;

/// <summary>Pure text formatting helpers used by character creation prompts and racial bios.</summary>
public static class CharCreationTextRules
{
    /// <summary>Formats a classic <c>%s</c> template string using positional arguments.</summary>
    public static string FormatPrintf(string format, params ReadOnlySpan<string> args)
    {
        if (args.Length == 0 || !format.Contains("%s", StringComparison.Ordinal))
            return format;

        var sb = new StringBuilder(format.Length + 32);
        var argIdx = 0;

        for (var i = 0; i < format.Length; i++)
        {
            if (format[i] == '%' && i + 1 < format.Length && format[i + 1] == 's' && argIdx < args.Length)
            {
                sb.Append(args[argIdx++]);
                i++;
                continue;
            }

            sb.Append(format[i]);
        }

        return sb.ToString();
    }

    /// <summary>Wraps text at space boundaries using a fixed character column width, inserting carriage returns.</summary>
    public static string WrapDosCstrLines(string text, int width)
    {
        if (string.IsNullOrEmpty(text) || width <= 0)
            return text;

        var buf = text.ToCharArray();
        var cursor = 0;
        var remaining = buf.Length;

        while (remaining > width)
        {
            cursor += width;
            remaining -= width;
            var broke = false;

            while (cursor >= 0 && cursor < buf.Length)
            {
                if (buf[cursor] == ' ')
                {
                    buf[cursor] = '\r';
                    cursor++;
                    broke = true;
                    break;
                }

                cursor--;
                remaining++;
            }

            if (!broke)
                break;
        }

        return new string(buf);
    }

    /// <summary>Replaces the male possessive phrase in a race bio with the female prefix when applicable.</summary>
    public static string ApplyFemalePronoun(string bio, string matchPhrase, string replacePrefix)
    {
        if (string.IsNullOrEmpty(matchPhrase) || string.IsNullOrEmpty(replacePrefix))
            return bio;

        var idx = bio.IndexOf(matchPhrase, StringComparison.Ordinal);

        if (idx < 0 || idx + replacePrefix.Length > bio.Length)
            return bio;

        return string.Concat(bio.AsSpan(0, idx), replacePrefix, bio.AsSpan(idx + replacePrefix.Length));
    }

    /// <summary>Formats a signed integer with an explicit leading <c>+</c> for non-negative values.</summary>
    public static string FormatSigned(int value) =>
        value >= 0 ? $"+{value}" : value.ToString(CultureInfo.InvariantCulture);
}
