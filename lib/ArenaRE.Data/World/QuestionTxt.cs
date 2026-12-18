namespace ArenaRE;

/// <summary>Parser for QUESTION.TXT containing the 40 character-creation archetype questions.</summary>
public class QuestionTxt(IReadOnlyList<QuizQuestion> questions)
{
    /// <summary>Gets all parsed questions in file order.</summary>
    public IReadOnlyList<QuizQuestion> Questions => questions;

    /// <summary>Parses QUESTION.TXT bytes into clean prompt and answer entries.</summary>
    public static QuestionTxt Parse(ReadOnlySpan<byte> data)
    {
        var text = Encoding.Latin1.GetString(data).Replace("\r\n", "\n").Replace('\r', '\n');
        var list = new List<QuizQuestion>(40);
        var currentNum = 0;
        var prompt = new StringBuilder();
        var options = new List<QuizOption>(3);
        var currentOption = new StringBuilder();
        var inOptions = false;

        foreach (var rawLine in text.Split('\n'))
        {
            var trimmed = rawLine.Trim();

            if (trimmed.Length == 0)
                continue;

            if (TryParseQuestionStart(trimmed, out var qNum, out var rest))
            {
                FlushQuestion(list, currentNum, prompt, options, currentOption, ref inOptions);
                currentNum = qNum;
                prompt.Append(rest);
                continue;
            }

            if (IsOptionPrefix(trimmed))
            {
                if (inOptions)
                    FlushOption(options, currentOption);

                inOptions = true;
                currentOption.Append(trimmed[2..].Trim());
                continue;
            }

            if (inOptions)
                AppendWithSpace(currentOption, trimmed);
            else AppendWithSpace(prompt, trimmed);
        }

        FlushQuestion(list, currentNum, prompt, options, currentOption, ref inOptions);
        return new(list);
    }

    private static void FlushQuestion(
        List<QuizQuestion> list,
        int qNum,
        StringBuilder prompt,
        List<QuizOption> options,
        StringBuilder currentOption,
        ref bool inOptions)
    {
        if (inOptions)
            FlushOption(options, currentOption);

        if (qNum > 0 && options.Count > 0)
            list.Add(new(qNum, prompt.ToString().Trim(), [.. options]));

        prompt.Clear();
        options.Clear();
        inOptions = false;
    }

    private static void FlushOption(List<QuizOption> options, StringBuilder builder)
    {
        var raw = builder.ToString().Trim();
        builder.Clear();

        if (raw.Length == 0)
            return;

        var archetype = QuizArchetype.Thief;
        var openParen = raw.LastIndexOf('(');
        var closeParen = raw.LastIndexOf(')');

        if (openParen >= 0 && closeParen > openParen)
        {
            var tag = raw.AsSpan(openParen + 1, closeParen - openParen - 1).Trim();

            if (tag.Length > 0)
            {
                var ch = char.ToLowerInvariant(tag[^1]);
                archetype = ch == 'v' ? QuizArchetype.Warrior : ch == 'l' ? QuizArchetype.Mage : QuizArchetype.Thief;
            }

            raw = raw[..openParen].Trim();
        }

        options.Add(new(raw, archetype));
    }

    private static bool TryParseQuestionStart(string line, out int number, out string remainder)
    {
        number = 0;
        remainder = string.Empty;
        var dot = line.IndexOf('.');

        if (dot <= 0 || dot > 3)
            return false;

        if (!int.TryParse(line.AsSpan(0, dot), NumberStyles.Integer, CultureInfo.InvariantCulture, out number))
            return false;

        remainder = line[(dot + 1)..].Trim();
        return true;
    }

    private static bool IsOptionPrefix(string line) =>
        line.Length >= 2 && (line[0] == 'a' || line[0] == 'b' || line[0] == 'c') && line[1] == ')';

    private static void AppendWithSpace(StringBuilder builder, string fragment)
    {
        if (builder.Length > 0)
            builder.Append(' ');

        builder.Append(fragment);
    }
}
