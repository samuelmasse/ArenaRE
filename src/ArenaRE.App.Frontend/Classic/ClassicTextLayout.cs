namespace ArenaRE;

/// <summary>Pure word-wrapping layout helper for classic Arena bitmap fonts.</summary>
public static class ClassicTextLayout
{
    /// <summary>Splits <paramref name="text"/> into lines fitting within <paramref name="maxWidth"/> pixels.</summary>
    public static List<string> WrapText(ArenaFont font, string text, int maxWidth)
    {
        var lines = new List<string>();
        var paragraphs = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');

        for (var p = 0; p < paragraphs.Length; p++)
        {
            var words = paragraphs[p].Split(' ', StringSplitOptions.RemoveEmptyEntries);

            if (words.Length == 0)
            {
                lines.Add(string.Empty);
                continue;
            }

            var current = words[0];

            for (var w = 1; w < words.Length; w++)
            {
                var candidate = $"{current} {words[w]}";

                if (font.MeasureText(candidate) <= maxWidth)
                    current = candidate;
                else
                {
                    lines.Add(current);
                    current = words[w];
                }
            }

            lines.Add(current);
        }

        return lines;
    }
}
