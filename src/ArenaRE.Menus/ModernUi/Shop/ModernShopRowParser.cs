namespace ArenaRE;

/// <summary>Parsed multi-column row values for a Modern Shop catalog or service menu entry.</summary>
public readonly record struct ModernShopRow(string Name, string Spec1, string Spec2, string Price);

/// <summary>
/// Parses Arena classic tab-stop shop list rows (<c>\t031Name\n\t2011\n\t228.5\n\t2351 gp</c>,
/// <c>\t20025 gp\nSpell</c>, and <c>Item - 25g</c>) into clean structured table columns.
/// </summary>
public static class ModernShopRowParser
{
    /// <summary>Resolves column headers and tabular layout flag for <paramref name="kind"/>.</summary>
    public static (bool IsTable, string Spec1Header, string Spec2Header, string PriceHeader) GetColumnHeaders(ArenaListKind kind) =>
        kind switch
        {
            ArenaListKind.StoreWeapons => (true, "HANDS", "WEIGHT", "PRICE"),
            ArenaListKind.StoreArmor => (true, "SLOT", "WEIGHT", "PRICE"),
            ArenaListKind.GuildMagic or ArenaListKind.NewPopList or ArenaListKind.TitledPopup =>
                (true, string.Empty, string.Empty, "PRICE"),
            _ => (false, string.Empty, string.Empty, string.Empty),
        };

    /// <summary>Parses a single raw shop menu or list string into clean display columns.</summary>
    public static ModernShopRow Parse(string? raw, ArenaListKind kind, bool isList)
    {
        if (string.IsNullOrEmpty(raw))
            return new(string.Empty, string.Empty, string.Empty, string.Empty);

        if (!isList)
            return new(CleanText(raw), string.Empty, string.Empty, string.Empty);

        if (raw.IndexOf('\n') >= 0)
            return ParseMultiLineTabRow(raw, kind);

        return ParseSingleLineRow(CleanText(raw));
    }

    /// <summary>Strips classic 3-digit <c>\tNNN</c> horizontal tab stops and inline color escapes from text.</summary>
    public static string CleanText(string? raw)
    {
        if (string.IsNullOrEmpty(raw))
            return string.Empty;

        var stripped = StripTabStopsAndColorCodes(raw);
        return CollapseWhitespace(ShopContextSeedRules.StripColorCodes(stripped));
    }

    private static ModernShopRow ParseMultiLineTabRow(string raw, ArenaListKind kind)
    {
        var parts = raw.Split('\n');
        var cleaned = new string[parts.Length];

        for (var i = 0; i < parts.Length; i++)
            cleaned[i] = CleanText(parts[i]);

        if (cleaned.Length >= 4 && kind == ArenaListKind.StoreWeapons)
        {
            var hands = cleaned[1].Length > 0 ? $"{cleaned[1]}H" : string.Empty;
            var weight = FormatWeight(cleaned[2]);
            return new(cleaned[0], hands, weight, FormatGp(cleaned[3]));
        }

        if (cleaned.Length >= 4 && kind == ArenaListKind.StoreArmor)
            return new(cleaned[0], cleaned[1], FormatWeight(cleaned[2]), FormatGp(cleaned[3]));

        if (cleaned.Length == 2 && LooksLikePrice(cleaned[0]))
            return new(cleaned[1], string.Empty, string.Empty, FormatGp(cleaned[0]));

        if (cleaned.Length >= 2)
        {
            var last = cleaned[^1];
            var name = cleaned[0];
            return LooksLikePrice(last)
                ? new(name, cleaned.Length > 2 ? cleaned[1] : string.Empty, string.Empty, FormatGp(last))
                : new(string.Join("  ", cleaned), string.Empty, string.Empty, string.Empty);
        }

        return new(cleaned[0], string.Empty, string.Empty, string.Empty);
    }

    private static ModernShopRow ParseSingleLineRow(string clean)
    {
        var dashIdx = clean.LastIndexOf(" - ", StringComparison.Ordinal);

        if (dashIdx > 0)
        {
            var rhs = clean[(dashIdx + 3)..].Trim();

            if (LooksLikePrice(rhs))
                return new(clean[..dashIdx].Trim(), string.Empty, string.Empty, FormatGp(rhs));
        }

        return new(clean, string.Empty, string.Empty, string.Empty);
    }

    private static string StripTabStopsAndColorCodes(string raw)
    {
        var sb = new StringBuilder(raw.Length);

        for (var i = 0; i < raw.Length; i++)
        {
            if (raw[i] == '\t')
            {
                if (i + 1 < raw.Length && char.IsAsciiDigit(raw[i + 1]))
                {
                    var digits = 0;

                    while (digits < 3 && i + 1 < raw.Length && char.IsAsciiDigit(raw[i + 1]))
                    {
                        i++;
                        digits++;
                    }
                }
                else if (i + 1 < raw.Length)
                    i++;

                continue;
            }

            sb.Append(raw[i] is '\r' or '\n' ? ' ' : raw[i]);
        }

        return sb.ToString();
    }

    private static string CollapseWhitespace(string s)
    {
        var sb = new StringBuilder(s.Length);
        var prevSpace = true;

        for (var i = 0; i < s.Length; i++)
        {
            var ch = s[i];

            if (char.IsWhiteSpace(ch))
            {
                if (!prevSpace)
                {
                    sb.Append(' ');
                    prevSpace = true;
                }

                continue;
            }

            sb.Append(ch);
            prevSpace = false;
        }

        return sb.ToString().TrimEnd();
    }

    private static bool LooksLikePrice(string s) =>
        s.Length >= 2
        && char.IsAsciiDigit(s[0])
        && (s.EndsWith(" gp", StringComparison.OrdinalIgnoreCase)
            || s.EndsWith("gp", StringComparison.OrdinalIgnoreCase)
            || s.EndsWith('g')
            || s.EndsWith('G'));

    private static string FormatGp(string rawPrice)
    {
        var trimmed = rawPrice.Trim();

        if (trimmed.EndsWith(" gp", StringComparison.OrdinalIgnoreCase))
            return $"{trimmed[..^3].Trim()} GP";

        if (trimmed.EndsWith("gp", StringComparison.OrdinalIgnoreCase))
            return $"{trimmed[..^2].Trim()} GP";

        if (trimmed.EndsWith('g') || trimmed.EndsWith('G'))
            return $"{trimmed[..^1].Trim()} GP";

        return trimmed;
    }

    private static string FormatWeight(string rawWeight)
    {
        if (string.IsNullOrEmpty(rawWeight))
            return string.Empty;

        return rawWeight.StartsWith('.') ? $"0{rawWeight} kg" : $"{rawWeight} kg";
    }
}
