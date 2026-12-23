namespace ArenaRE;

/// <summary>Loads, rolls, and resolves the 10-question character creation class quiz.</summary>
[World]
public class WorldCharCreationQuizSession(AppArenaContent content, ArenaRng rng)
{
    /// <summary>Number of questions asked in a single class-quiz run.</summary>
    public const int QuestionsPerRun = 10;

    private const int QuestionPoolSize = 40;
    private const int FallbackClassIndex = 12;

    private readonly List<QuizQuestion> activeQuestions = [];
    private readonly List<List<QuizScrollLine>> activeScrollLines = [];
    private readonly HashSet<int> usedNumbers = [];
    private LoadedQuizData loaded = new() { RawQuizByNumber = [], QuestionsByNumber = [], AllQuestions = [] };

    /// <summary>Gets the rolled 10-question sequence for the current quiz run.</summary>
    public IReadOnlyList<QuizQuestion> ActiveQuestions => activeQuestions;

    /// <summary>Gets whether the full 10-question pool and class resolution table are loaded.</summary>
    public bool HasFullQuiz => loaded.AllQuestions.Count >= QuestionsPerRun && loaded.ClassesDat != null;

    /// <summary>Gets the pre-parsed scroll lines for question <paramref name="questionIndex"/>, or null when out of range.</summary>
    public IReadOnlyList<QuizScrollLine>? GetScrollLines(int questionIndex) =>
        (uint)questionIndex < (uint)activeScrollLines.Count ? activeScrollLines[questionIndex] : null;

    /// <summary>Loads <c>CLASSES.DAT</c> and <c>QUESTION.TXT</c> from the mounted archive.</summary>
    public void LoadAssets()
    {
        activeQuestions.Clear();
        activeScrollLines.Clear();
        loaded.RawQuizByNumber.Clear();
        usedNumbers.Clear();
        loaded.QuestionsByNumber.Clear();
        loaded.AllQuestions = [];
        loaded.ClassesDat = null;

        if (!content.IsLoaded)
            return;

        if (content.Archive.TryReadAllBytes("CLASSES.DAT", out var classesBytes))
            loaded.ClassesDat = ClassesDat.Parse(classesBytes);

        if (!content.Archive.TryReadAllBytes("QUESTION.TXT", out var qBytes))
            return;

        loaded.AllQuestions = QuestionTxt.Parse(qBytes).Questions;

        for (var i = 0; i < loaded.AllQuestions.Count; i++)
            loaded.QuestionsByNumber[loaded.AllQuestions[i].Number] = loaded.AllQuestions[i];

        ParseRawQuizLines(qBytes);
    }

    /// <summary>Clears active session questions so classic mode can roll one question per quiz step.</summary>
    public void BeginIncrementalSession()
    {
        activeQuestions.Clear();
        activeScrollLines.Clear();
        usedNumbers.Clear();
    }

    /// <summary>Rolls one unique question from the 1..40 pool using the world RNG and appends it to the active session.</summary>
    public bool RollNextQuestion()
    {
        if (loaded.AllQuestions.Count == 0 || activeQuestions.Count >= Math.Min(QuestionsPerRun, loaded.AllQuestions.Count))
            return false;

        var guard = 0;

        while (guard < 4096)
        {
            guard++;
            var pickedNumber = (int)(rng.Next() % QuestionPoolSize) + 1;

            if (!usedNumbers.Add(pickedNumber) || !loaded.QuestionsByNumber.TryGetValue(pickedNumber, out var q))
                continue;

            AddQuestion(q);
            return true;
        }

        for (var i = 0; i < loaded.AllQuestions.Count; i++)
        {
            var q = loaded.AllQuestions[i];

            if (!usedNumbers.Add(q.Number))
                continue;

            AddQuestion(q);
            return true;
        }

        return false;
    }

    /// <summary>Rolls 10 unique questions from the 1..40 pool using the world RNG.</summary>
    public void RollNewSession()
    {
        BeginIncrementalSession();
        var targetCount = Math.Min(QuestionsPerRun, loaded.AllQuestions.Count);

        while (activeQuestions.Count < targetCount && RollNextQuestion())
        {
        }
    }

    /// <summary>Resolves the final class index (0..17) from accumulated Warrior/Thief/Mage answer counts.</summary>
    public int ResolveClassId(int warriorCount, int thiefCount, int mageCount) =>
        loaded.ClassesDat != null
            ? loaded.ClassesDat.ResolveClassId(warriorCount, thiefCount, mageCount) & 0x1F
            : FallbackClassIndex;

    private void AddQuestion(QuizQuestion question)
    {
        activeQuestions.Add(question);

        if (loaded.RawQuizByNumber.TryGetValue(question.Number, out var rawLines))
            activeScrollLines.Add(rawLines);
        else activeScrollLines.Add([]);
    }

    private void ParseRawQuizLines(byte[] qBytes)
    {
        var text = Encoding.Latin1.GetString(qBytes).Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        var rawLines = text.Split('\n');
        var currentNum = 0;
        var currentOption = -1;
        var currentLines = new List<QuizScrollLine>();

        for (var i = 0; i < rawLines.Length; i++)
        {
            var rawLine = rawLines[i];
            var trimmed = rawLine.Trim();

            if (trimmed.Length == 0)
                continue;

            if (TryParseRawQuestionHeader(trimmed, out var qNum, out var afterNum))
            {
                FlushParsedQuestion(currentNum, currentLines);
                currentNum = qNum;
                currentOption = -1;
                currentLines.Add(new(BlankArchetypeTags(afterNum), -1));
                continue;
            }

            if (currentNum <= 0)
                continue;

            if (trimmed.Length >= 2 && trimmed[1] == ')' && trimmed[0] is 'a' or 'b' or 'c')
                currentOption = trimmed[0] - 'a';

            currentLines.Add(new(BlankArchetypeTags(rawLine.TrimEnd()), currentOption));
        }

        FlushParsedQuestion(currentNum, currentLines);
    }

    private void FlushParsedQuestion(int questionNumber, List<QuizScrollLine> lines)
    {
        if (questionNumber <= 0 || lines.Count == 0)
            return;

        var finalized = new List<QuizScrollLine>(lines.Count + 3) { new(string.Empty, -1) };
        finalized.AddRange(lines);
        finalized.Add(new(string.Empty, -1));
        finalized.Add(new(string.Empty, -1));
        loaded.RawQuizByNumber[questionNumber] = finalized;
        lines.Clear();
    }

    private static bool TryParseRawQuestionHeader(string trimmed, out int number, out string remainder)
    {
        number = 0;
        remainder = string.Empty;
        var dot = trimmed.IndexOf('.');

        if (dot <= 0 || dot > 3)
            return false;

        if (!int.TryParse(trimmed.AsSpan(0, dot), NumberStyles.Integer, CultureInfo.InvariantCulture, out number))
            return false;

        remainder = trimmed[(dot + 1)..];
        return true;
    }

    private static string BlankArchetypeTags(string line)
    {
        var open = line.IndexOf('(');

        while (open >= 0 && open + 3 < line.Length && line[open + 3] == ')')
        {
            line = string.Concat(line.AsSpan(0, open), "    ", line.AsSpan(open + 4));
            open = line.IndexOf('(', open + 4);
        }

        return line.TrimEnd();
    }

    private struct LoadedQuizData
    {
        public Dictionary<int, List<QuizScrollLine>> RawQuizByNumber;
        public Dictionary<int, QuizQuestion> QuestionsByNumber;
        public IReadOnlyList<QuizQuestion> AllQuestions;
        public ClassesDat? ClassesDat;
    }
}
