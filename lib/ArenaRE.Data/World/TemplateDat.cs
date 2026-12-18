namespace ArenaRE;

/// <summary>Indexed parser for TEMPLATE.DAT (#NNNN and #NNNNx dialogue, vision, bio, and quest text entries).</summary>
public class TemplateDat
{
    private readonly Dictionary<(int Id, char Suffix), List<List<string>>> sectionsByKey;
    private readonly Dictionary<int, (int Id, char Suffix)> firstKeyById;

    /// <summary>Gets the number of unique (ID, suffix) template entries indexed.</summary>
    public int EntryCount => sectionsByKey.Count;

    /// <summary>Initializes a template table from pre-indexed (id, suffix) variant lists.</summary>
    public TemplateDat(Dictionary<(int Id, char Suffix), List<string>> entriesByKey)
        : this(entriesByKey.ToDictionary(static kv => kv.Key, static kv => new List<List<string>> { kv.Value }))
    {
    }

    /// <summary>Initializes a template table from pre-indexed (id, suffix) climate-sectioned variant lists.</summary>
    public TemplateDat(Dictionary<(int Id, char Suffix), List<List<string>>> sectionsByKey)
    {
        this.sectionsByKey = sectionsByKey;
        firstKeyById = [];

        foreach (var key in sectionsByKey.Keys)
            firstKeyById.TryAdd(key.Id, key);
    }

    /// <summary>Parses TEMPLATE.DAT bytes into a (textId, suffix)-indexed lookup table.</summary>
    public static TemplateDat Parse(ReadOnlySpan<byte> data)
    {
        var text = Encoding.Latin1.GetString(data).Replace("\r\n", "\n").Replace('\r', '\n');
        var map = new Dictionary<(int Id, char Suffix), List<List<string>>>();
        List<string>? activeSection = null;
        var builder = new StringBuilder();

        foreach (var rawLine in text.Split('\n'))
        {
            if (rawLine.Length >= 2 && rawLine[0] == '#' && TryParseHeaderId(rawLine, out var nextId, out var nextSuffix))
            {
                if (activeSection != null)
                    FlushVariant(activeSection, builder);

                activeSection = StartSection(map, (nextId, nextSuffix));
                continue;
            }

            if (activeSection != null)
                AppendVariantsFromLine(rawLine, activeSection, builder);
        }

        if (activeSection != null)
            FlushVariant(activeSection, builder);

        return new(map);
    }

    /// <summary>Returns whether an unsuffixed entry exists for <paramref name="id"/>.</summary>
    public bool HasEntry(int id) => HasEntry(id, '\0');

    /// <summary>Returns whether an entry exists for (<paramref name="id"/>, <paramref name="suffix"/>).</summary>
    public bool HasEntry(int id, char suffix) => sectionsByKey.ContainsKey((id, NormalizeSuffix(suffix)));

    /// <summary>Attempts to retrieve variants for <paramref name="id"/>.</summary>
    public bool TryGet(int id, out IReadOnlyList<string> variants)
    {
        if (sectionsByKey.TryGetValue((id, '\0'), out var sections) && sections.Count > 0)
        {
            variants = sections[0];
            return true;
        }

        if (firstKeyById.TryGetValue(id, out var fallbackKey)
            && sectionsByKey.TryGetValue(fallbackKey, out sections)
            && sections.Count > 0)
        {
            variants = sections[0];
            return true;
        }

        variants = [];
        return false;
    }

    /// <summary>Attempts to retrieve variants for the exact (<paramref name="id"/>, <paramref name="suffix"/>) key.</summary>
    public bool TryGet(int id, char suffix, out IReadOnlyList<string> variants) =>
        TryGet(id, suffix, 0, out variants);

    /// <summary>Attempts to retrieve variants for the exact key and climate section index.</summary>
    public bool TryGet(int id, char suffix, int sectionIndex, out IReadOnlyList<string> variants)
    {
        if (sectionsByKey.TryGetValue((id, NormalizeSuffix(suffix)), out var sections) && sections.Count > 0)
        {
            var clamped = Math.Clamp(sectionIndex, 0, sections.Count - 1);
            variants = sections[clamped];
            return true;
        }

        variants = [];
        return false;
    }

    /// <summary>Returns the first text variant for <paramref name="textId"/>, or empty if absent.</summary>
    public string GetFirst(int textId) =>
        TryGet(textId, out var variants) && variants.Count > 0 ? variants[0] : string.Empty;

    /// <summary>Returns the first text variant for (<paramref name="id"/>, <paramref name="suffix"/>), or empty if absent.</summary>
    public string GetFirst(int id, char suffix) =>
        TryGet(id, suffix, out var variants) && variants.Count > 0 ? variants[0] : string.Empty;

    /// <summary>Selects a random variant using <paramref name="rollIndex"/> modulo variant count.</summary>
    public string PickVariant(int id, char suffix, int rollIndex)
    {
        if (!TryGet(id, suffix, out var variants) || variants.Count == 0)
            return string.Empty;

        var idx = ((rollIndex % variants.Count) + variants.Count) % variants.Count;
        return variants[idx];
    }

    /// <summary>Returns all text variants registered for <paramref name="textId"/>.</summary>
    public IReadOnlyList<string> GetVariants(int textId) => TryGet(textId, out var variants) ? variants : [];

    private static List<string> StartSection(
        Dictionary<(int Id, char Suffix), List<List<string>>> map,
        (int Id, char Suffix) key)
    {
        if (!map.TryGetValue(key, out var sections))
        {
            sections = [];
            map[key] = sections;
        }

        var section = new List<string>();
        sections.Add(section);
        return section;
    }

    private static void AppendVariantsFromLine(string rawLine, List<string> activeSection, StringBuilder builder)
    {
        var pos = 0;

        while (pos <= rawLine.Length)
        {
            var amp = rawLine.IndexOf('&', pos);

            if (amp >= 0)
            {
                var slice = rawLine[pos..amp];

                if (slice.Length > 0)
                    AppendLine(builder, slice);

                FlushVariant(activeSection, builder);
                pos = amp + 1;

                if (pos == rawLine.Length)
                    break;

                continue;
            }

            var tail = pos == 0 ? rawLine : rawLine[pos..];

            if (tail.Length > 0 || builder.Length > 0)
                AppendLine(builder, tail);

            break;
        }
    }

    private static char NormalizeSuffix(char suffix) =>
        suffix == '\0' ? '\0' : char.ToLowerInvariant(suffix);

    private static bool TryParseHeaderId(string line, out int id, out char suffix)
    {
        suffix = '\0';
        var end = 1;

        while (end < line.Length && line[end] >= '0' && line[end] <= '9')
            end++;

        if (end == 1 || !int.TryParse(line.AsSpan(1, end - 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out id))
        {
            id = -1;
            return false;
        }

        if (end < line.Length && char.IsAsciiLetter(line[end])
            && (end + 1 >= line.Length || char.IsWhiteSpace(line[end + 1])))
            suffix = char.ToLowerInvariant(line[end]);

        return true;
    }

    private static void AppendLine(StringBuilder builder, string line)
    {
        if (builder.Length > 0)
            builder.Append('\n');

        builder.Append(line.TrimEnd());
    }

    private static void FlushVariant(List<string> section, StringBuilder builder)
    {
        var trimmed = builder.ToString().Trim();
        builder.Clear();

        if (trimmed.Length == 0)
            return;

        section.Add(trimmed);
    }
}
