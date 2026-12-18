namespace ArenaRE;

/// <summary>Single question entry parsed from QUESTION.TXT.</summary>
public readonly record struct QuizQuestion(int Number, string Prompt, IReadOnlyList<QuizOption> Options);
