namespace ArenaRE;

/// <summary>Parses @FLATS and @SOUND lines for <see cref="InfParser"/>.</summary>
internal static class InfFlatSoundParser
{
    internal static void ParseFlatLine(
        string line,
        List<InfFlatEntry> flats,
        Dictionary<int, int> itemFlats,
        HashSet<int> usedItemFlats)
    {
        if (line[0] == '*')
        {
            ParseFlatDirective(line, flats.Count, itemFlats, usedItemFlats);
            return;
        }

        var tokens = line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);

        if (tokens.Length == 0)
            return;

        var name = tokens[0].StartsWith('-') ? tokens[0][1..] : tokens[0];
        sbyte yOff = 0;
        byte hScale = 0;
        byte nextFlag = 0;
        byte flags = 0;
        byte light = 0;

        for (var i = 1; i < tokens.Length; i++)
        {
            var tok = tokens[i];

            if (tok[0] == '#')
                break;

            if (tok.Length < 3 || tok[1] != ':' || !TryParseInt(tok.AsSpan(2), out var val))
                continue;

            switch (char.ToUpperInvariant(tok[0]))
            {
                case 'Y':
                    yOff = (sbyte)(val & 0xFF);
                    break;
                case 'H':
                    hScale = (byte)(val & 0xFF);
                    break;
                case 'N':
                    nextFlag = (byte)(val & 0xFF);
                    break;
                case 'F':
                    flags = (byte)(val & 0xFF);
                    break;
                default:
                    light = (byte)(val & 0xFF);
                    break;
            }
        }

        flats.Add(new(flats.Count, name, yOff, hScale, nextFlag, flags, light));
    }

    internal static void ParseSoundLine(string line, List<InfSoundEntry> sounds)
    {
        if (line[0] == '#')
            return;

        var commentIdx = line.IndexOf('#');

        if (commentIdx >= 0)
            line = line[..commentIdx];

        var parts = line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);

        if (parts.Length == 0)
            return;

        var id = parts.Length >= 2 && TryParseInt(parts[1], out var n) ? n : sounds.Count;
        sounds.Add(new(id, parts[0]));
    }

    internal static bool TryParseInt(ReadOnlySpan<char> s, out int value) =>
        int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);

    private static void ParseFlatDirective(
        string line,
        int flatLocal,
        Dictionary<int, int> itemFlats,
        HashSet<int> usedItemFlats)
    {
        var commentIdx = line.IndexOf('#');
        var directive = commentIdx >= 0 ? line[1..commentIdx] : line[1..];
        var parts = directive.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);

        if (parts.Length < 2 || !parts[0].Equals("ITEM", StringComparison.OrdinalIgnoreCase) || !TryParseInt(parts[1], out var itemId))
            return;

        itemFlats[itemId] = flatLocal;
        usedItemFlats.Add(flatLocal);

        if (itemId == 0x0E)
            usedItemFlats.Add(flatLocal + 1);
    }
}
